using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class RiderToolsService(MotobuddyDbContext db, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<PageResult<SavedSearchResponse>> SearchesAsync(int riderId, SearchPage page, CancellationToken ct) =>
        db.SavedSearches.AsNoTracking().Where(x => x.RiderId == riderId && (page.Search == null || x.Label.Contains(page.Search)))
            .OrderByDescending(x => x.Id).Select(x => new SavedSearchResponse(x.Id, x.Kind, x.Label, x.Name, x.Region,
                x.StyleId, x.SurfaceId, x.DifficultyId, x.MinKm, x.MaxKm, x.MinRating, x.Pace, x.HasSpace))
            .ToPageAsync(page, ct);

    public async Task<SavedSearchResponse> SaveSearchAsync(int riderId, SavedSearchRequest request, CancellationToken ct)
    {
        var kind = AdminService.OneOf(request.Kind, "route", "ride");
        if (request.MinKm > request.MaxKm) throw ServiceException.Invalid("Minimum distance exceeds maximum distance.");
        if (request.Pace is RidePace pace && !Enum.IsDefined(pace)) throw ServiceException.Invalid("Choose a valid pace.");
        var filters = new (int? Id, CategoryKind Kind)[]
        {
            (request.StyleId, CategoryKind.RidingStyle), (request.SurfaceId, CategoryKind.Surface),
            (request.DifficultyId, CategoryKind.Difficulty)
        };
        var selected = filters.Where(x => x.Id != null).Select(x => x.Id!.Value).ToArray();
        if (selected.Length > 0)
        {
            var matching = await db.Categories.Where(x => selected.Contains(x.Id) && x.IsActive)
                .Select(x => new { x.Id, x.Kind }).ToListAsync(ct);
            if (filters.Any(filter => filter.Id != null && !matching.Any(x => x.Id == filter.Id && x.Kind == filter.Kind)))
                throw ServiceException.Invalid("Choose active categories that match the saved filters.");
        }
        var search = new SavedSearch
        {
            RiderId = riderId, Kind = kind, Label = request.Label.Trim(), Name = request.Name?.Trim(), Region = request.Region?.Trim(),
            StyleId = request.StyleId, SurfaceId = request.SurfaceId, DifficultyId = request.DifficultyId,
            MinKm = request.MinKm, MaxKm = request.MaxKm, MinRating = request.MinRating, Pace = request.Pace, HasSpace = request.HasSpace
        };
        db.SavedSearches.Add(search);
        await db.SaveChangesAsync(ct);
        return new(search.Id, search.Kind, search.Label, search.Name, search.Region, search.StyleId,
            search.SurfaceId, search.DifficultyId, search.MinKm, search.MaxKm, search.MinRating, search.Pace, search.HasSpace);
    }

    public async Task DeleteSearchAsync(int riderId, int id, CancellationToken ct) =>
        await db.SavedSearches.Where(x => x.Id == id && x.RiderId == riderId).ExecuteDeleteAsync(ct);

    public async Task<PreferencesResponse> PreferencesAsync(int riderId, CancellationToken ct) =>
        ToPreferences(await db.Preferences.AsNoTracking().SingleOrDefaultAsync(x => x.RiderId == riderId, ct) ?? new());

    public async Task<PreferencesResponse> UpdatePreferencesAsync(int riderId, PreferencesRequest request, CancellationToken ct)
    {
        var prefs = await db.Preferences.FindAsync([riderId], ct);
        if (prefs is null)
        {
            prefs = new RiderPreferences { RiderId = riderId };
            db.Preferences.Add(prefs);
        }
        prefs.RideRegistration = request.RideRegistration;
        prefs.RideChanges = request.RideChanges;
        prefs.Messages = request.Messages;
        prefs.SavedSearches = request.SavedSearches;
        prefs.Announcements = request.Announcements;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.IsUniqueViolation())
        { throw ServiceException.Conflict("Preferences changed. Retry your update."); }
        return ToPreferences(prefs);
    }

    private static PreferencesResponse ToPreferences(RiderPreferences prefs) =>
        new(prefs.RideRegistration, prefs.RideChanges, prefs.Messages, prefs.SavedSearches, prefs.Announcements);

    private IQueryable<FeatureNotice> VisibleNotices(int riderId)
    {
        var routes = db.VisibleRoutes(riderId).Where(x => x.Visibility == RouteVisibility.Public);
        var rides = db.VisibleRides(riderId);
        var blocked = db.BlockedPeers(riderId);
        return db.FeatureNotices.Where(x => x.RiderId == riderId
            && (x.RouteId == null || routes.Any(r => r.Id == x.RouteId))
            && (x.RideId == null || rides.Any(r => r.Id == x.RideId
                && (x.Kind != "message" || r.OrganizerId == riderId ||
                    r.Participants.Any(p => p.RiderId == riderId && p.Status == ParticipationStatus.Accepted))))
            && (x.PeerId == null || !blocked.Contains(x.PeerId.Value) && db.Riders.Any(p => p.Id == x.PeerId && p.IsActive))
            && !db.Preferences.Any(p => p.RiderId == riderId &&
                (x.Kind == "message" && !p.Messages || x.Kind == "savedSearch" && !p.SavedSearches
                    || x.Kind == "rideChange" && !p.RideChanges)));
    }

    public Task<PageResult<FeatureNoticeResponse>> NoticesAsync(int riderId, PageQuery page, CancellationToken ct) =>
        VisibleNotices(riderId).AsNoTracking().OrderByDescending(x => x.Id)
            .Select(x => new FeatureNoticeResponse(x.Id, x.RouteId, x.RideId, x.PeerId, x.Kind,
                x.Kind == "message" ? "New message" : x.Kind == "savedSearch" ? "Saved search match" : "Ride update",
                x.Text, x.IsRead, x.CreatedAt)).ToPageAsync(page, ct);

    public async Task MarkReadAsync(int riderId, int id, CancellationToken ct)
    {
        if (await VisibleNotices(riderId).Where(x => x.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.IsRead, true), ct) == 0)
            throw ServiceException.Missing("Notification not available.");
    }

    internal async Task RoutePublishedAsync(MotorcycleRoute route, string regionName, CancellationToken ct)
    {
        var searches = await MatchableSearches("route", route.AuthorId, ct);
        var ratings = route.Id == 0 ? [] : await db.Ratings.AsNoTracking().Where(x => x.RouteId == route.Id && x.Rider.IsActive)
            .Select(x => new { x.RiderId, x.Stars }).ToListAsync(ct);
        var ratingAuthors = ratings.Select(x => x.RiderId).Distinct().ToArray();
        var ratingBlocks = await db.Blocks.AsNoTracking().Where(x => ratingAuthors.Contains(x.BlockerId)
            || ratingAuthors.Contains(x.BlockedId)).ToListAsync(ct);
        foreach (var search in searches.Where(x => Contains(route.Name, x.Name) && Contains(regionName, x.Region)
            && (x.StyleId == null || route.StyleId == x.StyleId) && (x.SurfaceId == null || route.SurfaceId == x.SurfaceId)
            && (x.DifficultyId == null || route.DifficultyId == x.DifficultyId)
            && (x.MinKm == null || route.DistanceMeters >= x.MinKm * 1000)
            && (x.MaxKm == null || route.DistanceMeters <= x.MaxKm * 1000)
            && (x.MinRating == null || ratings.Where(r => !ratingBlocks.Any(b =>
                b.BlockerId == r.RiderId && b.BlockedId == x.RiderId || b.BlockedId == r.RiderId && b.BlockerId == x.RiderId))
                .Average(r => (double?)r.Stars) >= x.MinRating))
            .GroupBy(x => x.RiderId).Select(x => x.First()))
        {
            if (route.Id != 0 && await db.FeatureNotices.AnyAsync(x => x.RouteId == route.Id
                && x.Kind == "savedSearch" && x.RiderId == search.RiderId, ct)) continue;
            db.FeatureNotices.Add(new FeatureNotice { RiderId = search.RiderId, Kind = "savedSearch", Route = route,
                Text = $"New route matching {search.Label}: {route.Name}", CreatedAt = Now });
        }
    }

    internal async Task RidePublishedAsync(GroupRide ride, CancellationToken ct)
    {
        var searches = await MatchableSearches("ride", ride.OrganizerId, ct);
        var blockedByAuthor = await db.BlockedPeers(ride.Route.AuthorId).ToListAsync(ct);
        foreach (var search in searches.Where(x => Contains(ride.Title, x.Name)
            && (!HasValue(x.Region) || ride.Route.Visibility == RouteVisibility.Public && Contains(ride.Route.RegionCategory.Name, x.Region))
            && (x.Pace == null || x.Pace == ride.Pace) && !blockedByAuthor.Contains(x.RiderId))
            .GroupBy(x => x.RiderId).Select(x => x.First()))
            db.FeatureNotices.Add(new FeatureNotice { RiderId = search.RiderId, Kind = "savedSearch", Ride = ride,
                Text = $"New ride matching {search.Label}: {ride.Title}", CreatedAt = Now });
    }

    internal async Task MessageNoticesAsync(int senderId, string kind, int id, CancellationToken ct)
    {
        var blocked = db.BlockedPeers(senderId);
        var recipients = db.Riders.AsNoTracking().Where(x => x.Id != senderId && x.IsActive && !blocked.Contains(x.Id)
            && !db.Preferences.Any(p => p.RiderId == x.Id && !p.Messages));
        var ids = kind == "direct"
            ? await recipients.Where(x => x.Id == id).Select(x => x.Id).ToListAsync(ct)
            : await recipients.Where(x => db.Rides.Any(r => r.Id == id && !r.IsHidden && !r.Route.IsHidden
                && !db.Blocks.Any(b => b.BlockerId == x.Id && (b.BlockedId == r.OrganizerId || b.BlockedId == r.Route.AuthorId)
                    || b.BlockedId == x.Id && (b.BlockerId == r.OrganizerId || b.BlockerId == r.Route.AuthorId))
                && (r.OrganizerId == x.Id
                || r.Participants.Any(p => p.RiderId == x.Id && p.Status == ParticipationStatus.Accepted))))
                .Select(x => x.Id).ToListAsync(ct);

        foreach (var recipient in ids)
            db.FeatureNotices.Add(new FeatureNotice { RiderId = recipient, Kind = "message",
                PeerId = senderId, RideId = kind == "ride" ? id : null,
                Text = kind == "ride" ? "New message in a ride chat" : "New direct message", CreatedAt = Now });
    }

    public async Task<PageResult<RoadAlertResponse>> AlertsAsync(int routeId, int riderId, SearchPage page, CancellationToken ct)
    {
        var now = Now;
        await RequireRouteAsync(routeId, riderId, ct);
        return await db.RoadAlerts.AsNoTracking().Where(x => x.RouteId == routeId && x.ExpiresAt > now && !x.IsHidden
            && x.Rider.IsActive && !db.BlockedPeers(riderId).Contains(x.RiderId))
            .Where(x => page.Search == null || x.Text.Contains(page.Search))
            .OrderByDescending(x => x.Id)
            .Select(x => new RoadAlertResponse(x.Id, x.RiderId, x.Rider.DisplayName, x.Kind, x.Text, x.ExpiresAt)).ToPageAsync(page, ct);
    }

    public async Task SubmitAlertAsync(int routeId, int riderId, RoadAlertRequest request, CancellationToken ct)
    {
        var now = Now;
        var kind = AdminService.OneOf(request.Kind, "Roadworks", "Closure", "SurfaceDamage", "Other");
        if (request.ExpiresAt <= now || request.ExpiresAt > now.AddDays(30))
            throw ServiceException.Invalid("Expiry must be within the next 30 days.");
        await RequireRouteAsync(routeId, riderId, ct);
        db.RoadAlerts.Add(new RoadAlert { RiderId = riderId, RouteId = routeId, Kind = kind,
            Text = request.Text.Trim(), ExpiresAt = request.ExpiresAt.UtcDateTime, CreatedAt = now });
        await db.SaveChangesAsync(ct);
    }

    private async Task RequireRouteAsync(int id, int riderId, CancellationToken ct)
    {
        if (!await db.VisibleRoutes(riderId).AnyAsync(x => x.Id == id && x.Visibility == RouteVisibility.Public, ct))
            throw ServiceException.Missing("Public route not available.");
    }

    private Task<List<SavedSearch>> MatchableSearches(string kind, int publisher, CancellationToken ct) =>
        db.SavedSearches.AsNoTracking().Where(x => x.Kind == kind && x.RiderId != publisher && x.Rider.IsActive
            && !db.BlockedPeers(publisher).Contains(x.RiderId)
            && !db.Preferences.Any(p => p.RiderId == x.RiderId && !p.SavedSearches))
            .OrderBy(x => x.Id).ToListAsync(ct);

    private static bool HasValue(string? value) => !string.IsNullOrWhiteSpace(value);
    private static bool Contains(string value, string? term) => !HasValue(term) || value.Contains(term!, StringComparison.OrdinalIgnoreCase);
}
