using System.Data;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class RideService(MotobuddyDbContext db, RiderToolsService tools, WeatherService weather, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<PageResult<RideSummary>> UpcomingAsync(int riderId, RideSearch page, CancellationToken ct)
    {
        var name = page.Name?.Trim().ToUpperInvariant();
        var region = page.Region?.Trim().ToUpperInvariant();
        if (page.Pace is RidePace pace && !Enum.IsDefined(pace)) throw ServiceException.Invalid("Choose a valid pace.");
        return db.VisibleRides(riderId).AsNoTracking().Where(x => x.Status == RideStatus.Scheduled && x.StartsAt > Now
            && (name == null || x.Title.ToUpper().Contains(name))
            && (region == null || x.Route.Visibility == RouteVisibility.Public && x.Route.RegionCategory.Name.ToUpper().Contains(region))
            && (page.Pace == null || x.Pace == page.Pace)
            && (!page.HasSpace || x.Participants.Count(p => p.Status == ParticipationStatus.Accepted) < x.Capacity))
            .OrderBy(x => x.StartsAt).ThenBy(x => x.Id)
            .Select(SummaryFor(riderId)).ToPageAsync(page, ct);

    }

    public Task<PageResult<RideSummary>> MyRidesAsync(int riderId, PageQuery page, CancellationToken ct) =>
        db.VisibleRides(riderId).AsNoTracking().Where(x => x.OrganizerId == riderId || x.Participants.Any(p => p.RiderId == riderId))
            .OrderByDescending(x => x.StartsAt).ThenBy(x => x.Id)
            .Select(SummaryFor(riderId)).ToPageAsync(page, ct);

    public async Task<RideDetails> GetAsync(int rideId, int riderId, CancellationToken ct)
    {
        var rides = db.VisibleRides(riderId).AsNoTracking().Where(x => x.Id == rideId);
        var ride = await rides.Select(SummaryFor(riderId)).SingleOrDefaultAsync(ct)
            ?? throw ServiceException.Missing("Ride not found.");
        var participation = await db.Participations.AsNoTracking()
            .Where(x => x.RideId == rideId && x.RiderId == riderId)
            .Select(x => (ParticipationStatus?)x.Status).SingleOrDefaultAsync(ct);
        var attended = await db.Participations.AnyAsync(x => x.RideId == rideId && x.RiderId == riderId && x.Attended, ct);
        var reviewed = await db.VerifiedReviews.AnyAsync(x => x.RideId == rideId && x.RiderId == riderId, ct);
        return new(ride, participation, attended, reviewed);
    }

    public async Task<PlannedPath> GetRoutePathAsync(int rideId, int riderId, CancellationToken ct)
    {
        var path = await db.VisibleRides(riderId).AsNoTracking().Where(x => x.Id == rideId
                && (x.Route.Visibility == RouteVisibility.Public || x.OrganizerId == riderId
                    || x.Participants.Any(p => p.RiderId == riderId && p.Status == ParticipationStatus.Accepted)))
            .Select(x => x.Route.PathJson).SingleOrDefaultAsync(ct)
            ?? throw ServiceException.Missing("Ride path not found.");
        return RouteService.ReadPath(path);
    }

    public Task<int> SaveAsync(int? rideId, int riderId, RideRequest request, CancellationToken ct) =>
        InScheduleTransactionAsync(token => SaveScheduleAsync(rideId, riderId, request, token), ct);

    private async Task<int> SaveScheduleAsync(int? rideId, int riderId, RideRequest request, CancellationToken ct)
    {
        var now = Now;
        var starts = request.StartsAt.UtcDateTime;
        if (starts <= now)
            throw ServiceException.Invalid("The ride must start in the future.");

        var route = await db.VisibleRoutes(riderId).Include(x => x.RegionCategory)
            .SingleOrDefaultAsync(x => x.Id == request.RouteId && x.Author.IsActive, ct)
            ?? throw ServiceException.Missing("Route not found.");

        GroupRide ride;
        if (rideId is int id)
        {
            ride = await OrganizerRideAsync(id, riderId, ct);
            RequireUpcoming(ride, now);
            if (request.Capacity < AcceptedCount(ride))
                throw ServiceException.Conflict("Capacity cannot be lower than the number of accepted participants.");
            foreach (var participant in ride.Participants.Where(IsRegistered))
                Notify(ride.Id, participant.RiderId, "rideUpdated", now);
        }
        else
        {
            ride = new GroupRide
            {
                RouteId = route.Id, OrganizerId = riderId,
                Title = request.Title, MeetingPlace = request.MeetingPlace, CreatedAt = now
            };
            db.Rides.Add(ride);
        }

        var riders = ride.Participants.Where(x => x.Status == ParticipationStatus.Accepted)
            .Select(x => x.RiderId).Append(riderId).ToArray();
        var duration = Math.Max(1, Math.Ceiling(route.DurationSeconds));
        if ((DateTime.MaxValue - starts).TotalSeconds <= duration)
            throw ServiceException.Invalid("The planned ride must end before the latest supported date.");
        await EnsureAvailableAsync(riders, rideId, starts, duration, ct);

        ride.Route = route;
        ride.EstimatedDurationSeconds = duration;
        ride.Title = request.Title.Trim();
        ride.StartsAt = starts;
        ride.MeetingPlace = request.MeetingPlace.Trim();
        ride.Pace = request.Pace;
        ride.Capacity = request.Capacity;
        ride.Approval = request.Approval;

        // A simultaneous route visibility change must observe this event or conflict with this save.
        route.Version = Guid.NewGuid();
        if (rideId == null) await tools.RidePublishedAsync(ride, ct);
        await SaveChangeAsync(ride, ct);
        return ride.Id;
    }

    public async Task CancelAsync(int rideId, int riderId, CancellationToken ct)
    {
        var ride = await OrganizerRideAsync(rideId, riderId, ct);
        if (ride.Status == RideStatus.Cancelled)
            return;
        var now = Now;
        RequireUpcoming(ride, now);
        RideLifecycle.Cancel(ride);
        foreach (var participant in ride.Participants.Where(IsRegistered))
            Notify(rideId, participant.RiderId, "rideCancelled", now);
        await SaveChangeAsync(ride, ct);
    }

    public Task<ParticipationStatus> JoinAsync(int rideId, int riderId, CancellationToken ct) =>
        InScheduleTransactionAsync(token => RegisterAsync(rideId, riderId, token), ct);

    private async Task<ParticipationStatus> RegisterAsync(int rideId, int riderId, CancellationToken ct)
    {
        var ride = await TrackedRideAsync(rideId, riderId, ct);
        var now = Now;
        RequireUpcoming(ride, now);
        if (riderId == ride.OrganizerId)
            throw ServiceException.Invalid("The organizer already has access to the ride.");

        var participation = ride.Participants.SingleOrDefault(p => p.RiderId == riderId);
        if (participation is not null && (IsRegistered(participation) || participation.Status == ParticipationStatus.Removed))
            throw ServiceException.Conflict("You already have a registration or were removed from this ride.");
        RequireSeat(ride);
        if (ride.Approval == RideApproval.Open)
            await EnsureAvailableAsync([riderId], rideId, ride.StartsAt, ride.EstimatedDurationSeconds, ct);

        if (participation is null)
        {
            participation = new Participation { RideId = rideId, RiderId = riderId };
            ride.Participants.Add(participation);
        }
        TransitionRegistration(participation, riderId,
            ride.Approval == RideApproval.Open ? ParticipationStatus.Accepted : ParticipationStatus.Pending, now);
        Notify(rideId, ride.OrganizerId, participation.Status == ParticipationStatus.Pending ? "rideRequested" : "rideJoined", now);
        await SaveChangeAsync(ride, ct);
        return participation.Status;
    }

    public async Task WithdrawAsync(int rideId, int riderId, CancellationToken ct)
    {
        var ride = await db.Rides.Include(x => x.Participants).SingleOrDefaultAsync(x => x.Id == rideId
            && x.Participants.Any(p => p.RiderId == riderId), ct)
            ?? throw ServiceException.Missing("Ride not found.");
        var now = Now;
        RequireUpcoming(ride, now);
        var entry = ride.Participants.SingleOrDefault(x => x.RiderId == riderId && IsRegistered(x))
            ?? throw ServiceException.Missing("Active registration not found.");
        TransitionRegistration(entry, riderId, ParticipationStatus.Withdrawn, now);
        Notify(rideId, ride.OrganizerId, "rideWithdrawn", now);
        await SaveChangeAsync(ride, ct);
    }

    public async Task<PageResult<ParticipantResponse>> ParticipantsAsync(
        int rideId, int organizerId, PageQuery page, CancellationToken ct)
    {
        if (!await db.VisibleRides(organizerId).AnyAsync(x => x.Id == rideId && x.OrganizerId == organizerId, ct))
            throw ServiceException.Missing("Ride not found.");

        return await db.Participations.AsNoTracking().Where(x => x.RideId == rideId)
            .OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.RiderId)
            .Select(x => new ParticipantResponse(x.RiderId, x.Rider.DisplayName, x.Status, x.UpdatedAt, x.DecisionReason))
            .ToPageAsync(page, ct);
    }

    public async Task<PageResult<ParticipationEventResponse>> RegistrationHistoryAsync(
        int rideId, int organizerId, int riderId, PageQuery page, CancellationToken ct)
    {
        if (!await db.VisibleRides(organizerId).AnyAsync(x => x.Id == rideId && x.OrganizerId == organizerId, ct))
            throw ServiceException.Missing("Ride not found.");
        return await db.ParticipationEvents.AsNoTracking().Where(x => x.RideId == rideId && x.RiderId == riderId)
            .OrderByDescending(x => x.Id)
            .Select(x => new ParticipationEventResponse(x.Actor.DisplayName, x.Status, x.Reason, x.CreatedAt))
            .ToPageAsync(page, ct);
    }

    public Task DecideAsync(int rideId, int organizerId, int riderId, ParticipationDecisionRequest request, CancellationToken ct) =>
        InScheduleTransactionAsync(async token =>
        {
            await SaveDecisionAsync(rideId, organizerId, riderId, request, token);
            return true;
        }, ct);

    private async Task SaveDecisionAsync(int rideId, int organizerId, int riderId, ParticipationDecisionRequest request, CancellationToken ct)
    {
        var ride = await OrganizerRideAsync(rideId, organizerId, ct);
        var now = Now;
        RequireUpcoming(ride, now);
        var entry = ride.Participants.SingleOrDefault(x => x.RiderId == riderId && x.Status == ParticipationStatus.Pending)
            ?? throw ServiceException.Missing("Pending registration not found.");
        var reason = request.Reason?.Trim();
        if (request.Accept)
        {
            RequireSeat(ride);
            await EnsureAvailableAsync([riderId], rideId, ride.StartsAt, ride.EstimatedDurationSeconds, ct);
        }
        else if (string.IsNullOrEmpty(reason))
        {
            throw ServiceException.Invalid("Enter a reason for declining this registration.");
        }

        TransitionRegistration(entry, organizerId,
            request.Accept ? ParticipationStatus.Accepted : ParticipationStatus.Declined, now, reason);
        Notify(rideId, riderId, request.Accept ? "rideAccepted" : "rideDeclined", now, reason);
        await SaveChangeAsync(ride, ct);
    }

    public async Task RemoveAsync(int rideId, int organizerId, int riderId, CancellationToken ct)
    {
        var ride = await OrganizerRideAsync(rideId, organizerId, ct);
        var now = Now;
        RequireUpcoming(ride, now);
        var entry = ride.Participants.SingleOrDefault(x => x.RiderId == riderId && x.Status == ParticipationStatus.Accepted)
            ?? throw ServiceException.Missing("Accepted participant not found.");
        TransitionRegistration(entry, organizerId, ParticipationStatus.Removed, now);
        Notify(rideId, riderId, "rideRemoved", now);
        await SaveChangeAsync(ride, ct);
    }

    public async Task<WeatherForecast?> WeatherAsync(int id, int riderId, CancellationToken ct)
    {
        var ride = await db.VisibleRides(riderId).AsNoTracking().Where(x => x.Id == id)
            .Select(x => new { x.Status, x.StartsAt, x.Route.PathJson,
                CanSeePath = x.Route.Visibility == RouteVisibility.Public || x.OrganizerId == riderId
                    || x.Participants.Any(p => p.RiderId == riderId && p.Status == ParticipationStatus.Accepted) })
            .SingleOrDefaultAsync(ct) ?? throw ServiceException.Missing("Ride not found.");
        if (ride.Status != RideStatus.Scheduled || !ride.CanSeePath) return null;
        return await weather.GetAsync(RouteService.ReadPath(ride.PathJson).Geometry[0], ride.StartsAt, ct);
    }

    public async Task<PageResult<AttendanceResponse>> AttendanceAsync(int id, int riderId, SearchPage page, CancellationToken ct)
    {
        var ride = await OrganizerRideAsync(id, riderId, ct);
        return await db.Participations.AsNoTracking().Where(x => x.RideId == ride.Id
            && x.Status == ParticipationStatus.Accepted && (page.Search == null || x.Rider.DisplayName.Contains(page.Search)))
            .OrderBy(x => x.Rider.DisplayName).ThenBy(x => x.RiderId)
            .Select(x => new AttendanceResponse(x.RiderId, x.Rider.DisplayName, x.Attended)).ToPageAsync(page, ct);
    }

    public async Task CompleteAsync(int id, int riderId, AttendanceRequest request, CancellationToken ct)
    {
        var ride = await OrganizerRideAsync(id, riderId, ct);
        RideLifecycle.Complete(ride, Now);
        var selected = request.AttendedRiderIds.ToHashSet();
        var accepted = ride.Participants.Where(x => x.Status == ParticipationStatus.Accepted).ToList();
        if (!selected.IsSubsetOf(accepted.Select(x => x.RiderId)))
            throw ServiceException.Invalid("Only accepted participants can be marked present.");
        foreach (var participant in accepted)
            participant.Attended = selected.Contains(participant.RiderId);
        await SaveChangeAsync(ride, ct);
    }

    public async Task<PageResult<VerifiedReviewResponse>> VerifiedReviewsAsync(int id, int riderId, PageQuery page, CancellationToken ct)
    {
        if (!await db.VisibleRides(riderId).AnyAsync(x => x.Id == id, ct)) throw ServiceException.Missing("Ride not found.");
        return await db.VerifiedReviews.AsNoTracking().Where(x => x.RideId == id && x.Rider.IsActive
            && !db.BlockedPeers(riderId).Contains(x.RiderId))
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.RiderId)
            .Select(x => new VerifiedReviewResponse(x.RiderId, x.Rider.DisplayName, x.Stars, x.Review, x.CreatedAt))
            .ToPageAsync(page, ct);
    }

    public async Task ReviewAsync(int id, int riderId, RouteRatingRequest request, CancellationToken ct)
    {
        if (!await db.VisibleRides(riderId).AnyAsync(x => x.Id == id && x.Status == RideStatus.Completed
            && x.Participants.Any(p => p.RiderId == riderId && p.Attended), ct))
            throw ServiceException.Forbidden("A completed ride and confirmed attendance are required.");
        db.VerifiedReviews.Add(new VerifiedReview { RideId = id, RiderId = riderId,
            Stars = request.Stars, Review = request.Review?.Trim(), CreatedAt = Now });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        { throw ServiceException.Conflict("You have already reviewed this ride."); }
    }

    private async Task<GroupRide> TrackedRideAsync(int rideId, int riderId, CancellationToken ct) =>
        await db.VisibleRides(riderId).Include(x => x.Participants).SingleOrDefaultAsync(x => x.Id == rideId, ct)
        ?? throw ServiceException.Missing("Ride not found.");

    private async Task<GroupRide> OrganizerRideAsync(int rideId, int riderId, CancellationToken ct)
    {
        var ride = await TrackedRideAsync(rideId, riderId, ct);
        if (ride.OrganizerId != riderId)
            throw ServiceException.Missing("Ride not found.");
        return ride;
    }

    private Task<T> InScheduleTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            var result = await action(token);
            await transaction.CommitAsync(token);
            return result;
        }, ct);

    private async Task EnsureAvailableAsync(int[] riders, int? currentRide, DateTime starts, double duration, CancellationToken ct)
    {
        var ends = starts.AddSeconds(duration);
        var overlaps = await db.Rides.AnyAsync(x => x.Id != currentRide && x.Status == RideStatus.Scheduled
            && x.StartsAt < ends && x.StartsAt.AddSeconds(x.EstimatedDurationSeconds) > starts
            && (riders.Contains(x.OrganizerId) || x.Participants.Any(p =>
                p.Status == ParticipationStatus.Accepted && riders.Contains(p.RiderId))), ct);
        if (overlaps)
            throw ServiceException.Conflict("An organizer or accepted rider already has a ride during this time.");
    }

    private void TransitionRegistration(Participation entry, int actorId, ParticipationStatus next, DateTime now, string? reason = null)
    {
        var allowed = (entry.Status, next) switch
        {
            (0 or ParticipationStatus.Withdrawn or ParticipationStatus.Declined, ParticipationStatus.Pending or ParticipationStatus.Accepted) => true,
            (ParticipationStatus.Pending, ParticipationStatus.Accepted or ParticipationStatus.Declined or ParticipationStatus.Withdrawn) => true,
            (ParticipationStatus.Accepted, ParticipationStatus.Removed or ParticipationStatus.Withdrawn) => true,
            _ => false
        };
        if (!allowed)
            throw ServiceException.Conflict("This registration cannot move to the requested status.");

        entry.Status = next;
        entry.UpdatedAt = now;
        entry.DecisionReason = reason;
        db.ParticipationEvents.Add(new ParticipationEvent
        {
            Registration = entry, ActorId = actorId, Status = next, Reason = reason, CreatedAt = now
        });
    }

    private static void RequireUpcoming(GroupRide ride, DateTime now)
    {
        if (ride.Status != RideStatus.Scheduled || ride.StartsAt <= now)
            throw ServiceException.Conflict("This ride is no longer open for changes to registration or scheduling.");
    }

    private static bool IsRegistered(Participation participant) =>
        participant.Status is ParticipationStatus.Pending or ParticipationStatus.Accepted;

    private static int AcceptedCount(GroupRide ride) =>
        ride.Participants.Count(x => x.Status == ParticipationStatus.Accepted);

    private static void RequireSeat(GroupRide ride)
    {
        if (AcceptedCount(ride) >= ride.Capacity)
            throw ServiceException.Conflict("The ride is full.");
    }

    private async Task SaveChangeAsync(GroupRide ride, CancellationToken ct)
    {
        ride.Version = Guid.NewGuid();
        var notices = db.ChangeTracker.Entries<RiderNotification>().Where(x => x.State == EntityState.Added).ToList();
        if (notices.Count > 0)
        {
            var ids = notices.Select(x => x.Entity.RiderId).Distinct().ToArray();
            var preferences = await db.Preferences.AsNoTracking().Where(x => ids.Contains(x.RiderId))
                .ToDictionaryAsync(x => x.RiderId, ct);
            foreach (var entry in notices)
            {
                if (preferences.TryGetValue(entry.Entity.RiderId, out var prefs)
                    && (entry.Entity.Type is "rideUpdated" or "rideCancelled" ? !prefs.RideChanges : !prefs.RideRegistration))
                    entry.State = EntityState.Detached;
            }
        }
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw ServiceException.Conflict("The registration changed. Reload the ride and try again.");
        }
    }

    private void Notify(int rideId, int riderId, string type, DateTime now, string? detail = null) =>
        db.Notifications.Add(new RiderNotification { RideId = rideId, RiderId = riderId, Type = type, CreatedAt = now, Detail = detail });

    internal static Expression<Func<GroupRide, RideSummary>> SummaryFor(int riderId) => x => new RideSummary(
        x.Id, x.Route.Visibility == RouteVisibility.Public || x.Route.AuthorId == riderId ? x.RouteId : null,
        x.Title, x.OrganizerId, x.Organizer.DisplayName, x.StartsAt, x.MeetingPlace, x.Pace, x.Capacity,
        x.Participants.Count(p => p.Status == ParticipationStatus.Accepted), x.Approval, x.Status);
}
