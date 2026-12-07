using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class RideService(MotobuddyDbContext db, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<PageResult<RideSummary>> UpcomingAsync(int riderId, PageQuery page, CancellationToken ct) =>
        db.VisibleRides(riderId).AsNoTracking().Where(x => x.Status == RideStatus.Scheduled && x.StartsAt > Now)
            .OrderBy(x => x.StartsAt).ThenBy(x => x.Id)
            .Select(SummaryFor(riderId)).ToPageAsync(page, ct);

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
        return new(ride, participation);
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

    public async Task<int> SaveAsync(int? rideId, int riderId, RideRequest request, CancellationToken ct)
    {
        var now = Now;
        var starts = request.StartsAt.UtcDateTime;
        if (starts <= now)
            throw ServiceException.Invalid("The ride must start in the future.");

        var route = await db.VisibleRoutes(riderId)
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

        ride.Route = route;
        ride.Title = request.Title.Trim();
        ride.StartsAt = starts;
        ride.MeetingPlace = request.MeetingPlace.Trim();
        ride.Pace = request.Pace;
        ride.Capacity = request.Capacity;
        ride.Approval = request.Approval;

        // A simultaneous route visibility change must observe this event or conflict with this save.
        route.Version = Guid.NewGuid();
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
        ride.Status = RideStatus.Cancelled;
        foreach (var participant in ride.Participants.Where(IsRegistered))
            Notify(rideId, participant.RiderId, "rideCancelled", now);
        await SaveChangeAsync(ride, ct);
    }

    public async Task<ParticipationStatus> JoinAsync(int rideId, int riderId, CancellationToken ct)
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

        if (participation is null)
        {
            participation = new Participation { RideId = rideId, RiderId = riderId };
            ride.Participants.Add(participation);
        }
        participation.Status = ride.Approval == RideApproval.Open ? ParticipationStatus.Accepted : ParticipationStatus.Pending;
        participation.UpdatedAt = now;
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
        entry.Status = ParticipationStatus.Withdrawn;
        entry.UpdatedAt = now;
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
            .Select(x => new ParticipantResponse(x.RiderId, x.Rider.DisplayName, x.Status, x.UpdatedAt))
            .ToPageAsync(page, ct);
    }

    public async Task DecideAsync(int rideId, int organizerId, int riderId, bool accept, CancellationToken ct)
    {
        var ride = await OrganizerRideAsync(rideId, organizerId, ct);
        var now = Now;
        RequireUpcoming(ride, now);
        var entry = ride.Participants.SingleOrDefault(x => x.RiderId == riderId && x.Status == ParticipationStatus.Pending)
            ?? throw ServiceException.Missing("Pending registration not found.");
        if (accept)
            RequireSeat(ride);
        entry.Status = accept ? ParticipationStatus.Accepted : ParticipationStatus.Declined;
        entry.UpdatedAt = now;
        Notify(rideId, riderId, accept ? "rideAccepted" : "rideDeclined", now);
        await SaveChangeAsync(ride, ct);
    }

    public async Task RemoveAsync(int rideId, int organizerId, int riderId, CancellationToken ct)
    {
        var ride = await OrganizerRideAsync(rideId, organizerId, ct);
        var now = Now;
        RequireUpcoming(ride, now);
        var entry = ride.Participants.SingleOrDefault(x => x.RiderId == riderId && x.Status == ParticipationStatus.Accepted)
            ?? throw ServiceException.Missing("Accepted participant not found.");
        entry.Status = ParticipationStatus.Removed;
        entry.UpdatedAt = now;
        Notify(rideId, riderId, "rideRemoved", now);
        await SaveChangeAsync(ride, ct);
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
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw ServiceException.Conflict("The registration changed. Reload the ride and try again.");
        }
    }

    private void Notify(int rideId, int riderId, string type, DateTime now) =>
        db.Notifications.Add(new RiderNotification { RideId = rideId, RiderId = riderId, Type = type, CreatedAt = now });

    internal static Expression<Func<GroupRide, RideSummary>> SummaryFor(int riderId) => x => new RideSummary(
        x.Id, x.Route.Visibility == RouteVisibility.Public || x.Route.AuthorId == riderId ? x.RouteId : null,
        x.Title, x.OrganizerId, x.Organizer.DisplayName, x.StartsAt, x.MeetingPlace, x.Pace, x.Capacity,
        x.Participants.Count(p => p.Status == ParticipationStatus.Accepted), x.Approval, x.Status);
}
