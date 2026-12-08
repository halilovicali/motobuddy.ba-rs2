using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class RouteService(
    MotobuddyDbContext db, CategoryService categories, OsrmRoutingService routing, RiderToolsService tools, TimeProvider clock)
{
    public Task<PageResult<RouteSummary>> SearchAsync(int riderId, RouteSearch filter, CancellationToken ct)
    {
        if (filter.MinKm > filter.MaxKm)
            throw ServiceException.Invalid("Minimum distance must be less than or equal to maximum distance.");

        var routes = db.VisibleRoutes(riderId).AsNoTracking().Where(x => x.Visibility == RouteVisibility.Public);
        if (!string.IsNullOrWhiteSpace(filter.Name))
        {
            var name = filter.Name.Trim().ToUpperInvariant();
            routes = routes.Where(x => x.Name.ToUpper().Contains(name));
        }
        if (filter.RegionId is int regionId) routes = routes.Where(x => x.RegionId == regionId);
        if (!string.IsNullOrWhiteSpace(filter.Region))
        {
            var region = filter.Region.Trim().ToUpperInvariant();
            routes = routes.Where(x => x.RegionCategory.Name.ToUpper().Contains(region));
        }
        if (filter.StyleId is int style) routes = routes.Where(x => x.StyleId == style);
        if (filter.SurfaceId is int surface) routes = routes.Where(x => x.SurfaceId == surface);
        if (filter.DifficultyId is int difficulty) routes = routes.Where(x => x.DifficultyId == difficulty);
        if (filter.MinKm is double min) routes = routes.Where(x => x.DistanceMeters >= min * 1000);
        if (filter.MaxKm is double max) routes = routes.Where(x => x.DistanceMeters <= max * 1000);
        if (filter.MinRating is double rating)
        {
            var blocked = db.BlockedPeers(riderId);
            routes = routes.Where(x => x.Ratings.Where(y => y.Rider.IsActive && !blocked.Contains(y.RiderId))
                .Average(y => (double?)y.Stars) >= rating);
        }
        return ListAsync(routes, riderId, filter, ct);
    }

    public Task<PageResult<RouteSummary>> MyRoutesAsync(int riderId, PageQuery page, CancellationToken ct) =>
        ListAsync(db.VisibleRoutes(riderId).AsNoTracking().Where(x => x.AuthorId == riderId), riderId, page, ct);

    public Task<PageResult<RouteSummary>> FavoritesAsync(int riderId, PageQuery page, CancellationToken ct) =>
        ListAsync(db.VisibleRoutes(riderId).AsNoTracking()
            .Where(x => x.Author.IsActive && x.Favorites.Any(y => y.RiderId == riderId)), riderId, page, ct);

    public async Task<RouteDetails> GetAsync(int routeId, int riderId, CancellationToken ct)
    {
        var routes = db.VisibleRoutes(riderId).AsNoTracking()
            .Where(x => x.Id == routeId && x.Author.IsActive);
        var summary = await routes.Select(SummaryFor(riderId)).SingleOrDefaultAsync(ct)
            ?? throw ServiceException.Missing("Route not found.");
        var stored = await routes.Select(x => new
        {
            x.Description, x.PathJson,
            SourceRouteId = db.VisibleRoutes(riderId).Any(source => source.Id == x.SourceRouteId) ? x.SourceRouteId : null,
            IsFavorite = x.Favorites.Any(y => y.RiderId == riderId)
        }).SingleOrDefaultAsync(ct) ?? throw ServiceException.Missing("Route not found.");

        var myRating = await db.Ratings.AsNoTracking()
            .Where(x => x.RouteId == routeId && x.RiderId == riderId)
            .Select(ToRating).SingleOrDefaultAsync(ct);
        var upcoming = await db.VisibleRides(riderId).AsNoTracking()
            .Where(x => x.RouteId == routeId && x.Status == RideStatus.Scheduled && x.StartsAt > clock.GetUtcNow().UtcDateTime)
            .OrderBy(x => x.StartsAt).ThenBy(x => x.Id).Take(20)
            .Select(RideService.SummaryFor(riderId)).ToListAsync(ct);
        return new(summary, stored.Description, ReadPath(stored.PathJson), stored.IsFavorite, myRating, upcoming, stored.SourceRouteId);
    }

    public Task<int> SaveAsync(int? routeId, int riderId, RouteRequest request, CancellationToken ct) =>
        SaveRouteAsync(routeId, riderId, request, null, ct);

    public Task<int> ImportAsync(int riderId, GpxImportRequest request, CancellationToken ct) =>
        SaveRouteAsync(null, riderId, request.Route, GpxService.Parse(request.Gpx).Path, ct);

    public async Task<int> CloneAsync(int id, int riderId, CancellationToken ct)
    {
        var source = await RequireVisibleAsync(id, riderId, ct);
        if (source.Visibility != RouteVisibility.Public) throw ServiceException.Missing("Public route not found.");
        var clone = new MotorcycleRoute { AuthorId = riderId, SourceRouteId = id, Name = source.Name,
            RegionId = source.RegionId, Description = source.Description, Visibility = RouteVisibility.Private,
            StyleId = source.StyleId, SurfaceId = source.SurfaceId, DifficultyId = source.DifficultyId,
            PathJson = source.PathJson, DurationSeconds = source.DurationSeconds,
            DistanceMeters = source.DistanceMeters, CreatedAt = clock.GetUtcNow().UtcDateTime };
        db.Routes.Add(clone);
        await db.SaveChangesAsync(ct);
        return clone.Id;
    }

    public async Task<byte[]> ExportAsync(int id, int riderId, CancellationToken ct)
    {
        var route = await RequireVisibleAsync(id, riderId, ct);
        return GpxService.Export(route.Name, ReadPath(route.PathJson));
    }

    private async Task<int> SaveRouteAsync(int? routeId, int riderId, RouteRequest request,
        PlannedPath? importedPath, CancellationToken ct)
    {
        MotorcycleRoute? route = null;
        if (routeId is int id)
        {
            route = await db.Routes.VisibleTo(riderId).SingleOrDefaultAsync(x => x.Id == id && x.AuthorId == riderId, ct)
                ?? throw ServiceException.Missing("Route not found.");
            if (request.Visibility == RouteVisibility.Private && route.Visibility == RouteVisibility.Public
                && await db.Rides.AnyAsync(x => x.RouteId == id && x.OrganizerId != riderId
                    && x.Status == RideStatus.Scheduled && x.StartsAt > clock.GetUtcNow().UtcDateTime, ct))
                throw ServiceException.Conflict("Another organizer is using this route in a future ride.");
        }

        var currentPath = route is null ? null : ReadPath(route.PathJson);
        var path = importedPath ?? (currentPath is not null && currentPath.Waypoints.SequenceEqual(request.Waypoints)
            ? currentPath
            : await routing.PlanAsync(request.Waypoints, ct));
        var regionName = await categories.ValidateRouteCategoriesAsync(request, route, ct);

        if (route is null)
        {
            route = new MotorcycleRoute
            {
                AuthorId = riderId, Name = request.Name, RegionId = request.RegionId,
                PathJson = "", CreatedAt = clock.GetUtcNow().UtcDateTime
            };
            db.Routes.Add(route);
        }

        var publish = route.Visibility != RouteVisibility.Public && request.Visibility == RouteVisibility.Public;
        route.Name = request.Name.Trim();
        route.RegionId = request.RegionId;
        route.Description = request.Description?.Trim();
        route.StyleId = request.StyleId;
        route.SurfaceId = request.SurfaceId;
        route.DifficultyId = request.DifficultyId;
        route.Visibility = request.Visibility;
        route.PathJson = JsonSerializer.Serialize(path);
        route.DistanceMeters = path.DistanceMeters;
        route.DurationSeconds = path.DurationSeconds;
        route.Version = Guid.NewGuid();
        if (publish)
        {
            route.PublishedAt = clock.GetUtcNow().UtcDateTime;
            await tools.RoutePublishedAsync(route, regionName, ct);
        }
        await db.SaveChangesAsync(ct);
        return route.Id;
    }

    public async Task<PageResult<RouteRatingResponse>> RatingsAsync(int routeId, int riderId, PageQuery page, CancellationToken ct)
    {
        await RequireVisibleAsync(routeId, riderId, ct);
        return await db.Ratings.AsNoTracking().Where(x => x.RouteId == routeId
                && x.Rider.IsActive && !db.BlockedPeers(riderId).Contains(x.RiderId))
            .OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.RiderId)
            .Select(ToRating).ToPageAsync(page, ct);
    }

    public async Task<PageResult<VerifiedReviewResponse>> VerifiedReviewsAsync(int routeId, int riderId, PageQuery page, CancellationToken ct)
    {
        await RequireVisibleAsync(routeId, riderId, ct);
        return await db.VerifiedReviews.AsNoTracking().Where(x => x.Ride.RouteId == routeId && x.Rider.IsActive
            && !db.BlockedPeers(riderId).Contains(x.RiderId) && db.VisibleRides(riderId).Any(ride => ride.Id == x.RideId))
            .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.RideId).ThenBy(x => x.RiderId)
            .Select(x => new VerifiedReviewResponse(x.RiderId, x.Rider.DisplayName, x.Stars, x.Review, x.CreatedAt))
            .ToPageAsync(page, ct);
    }

    public async Task RateAsync(int routeId, int riderId, RouteRatingRequest request, CancellationToken ct)
    {
        var route = await RequireVisibleAsync(routeId, riderId, ct);
        if (route.Visibility != RouteVisibility.Public || route.AuthorId == riderId)
            throw ServiceException.Forbidden("You can rate public routes from other riders.");

        var rating = await db.Ratings.FindAsync([routeId, riderId], ct);
        if (rating is null)
        {
            rating = new RouteRating { RouteId = routeId, RiderId = riderId };
            db.Ratings.Add(rating);
        }
        rating.Stars = request.Stars;
        rating.Review = request.Review?.Trim();
        rating.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw ServiceException.Conflict("The rating changed. Retry the update.");
        }
    }

    public async Task SetFavoriteAsync(int routeId, int riderId, bool add, CancellationToken ct)
    {
        if (add)
            await RequireVisibleAsync(routeId, riderId, ct);

        var favorite = await db.Favorites.FindAsync([routeId, riderId], ct);
        if (add && favorite is null)
        {
            db.Favorites.Add(new RouteFavorite { RouteId = routeId, RiderId = riderId });
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                // The same favorite was added by a concurrent request.
            }
        }
        if (!add && favorite is not null)
        {
            await db.Favorites.Where(x => x.RouteId == routeId && x.RiderId == riderId).ExecuteDeleteAsync(ct);
        }
    }

    private async Task<MotorcycleRoute> RequireVisibleAsync(int routeId, int riderId, CancellationToken ct) =>
        await db.VisibleRoutes(riderId).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == routeId && x.Author.IsActive, ct)
        ?? throw ServiceException.Missing("Route not found.");

    internal static PlannedPath ReadPath(string json) => JsonSerializer.Deserialize<PlannedPath>(json)!;

    private Task<PageResult<RouteSummary>> ListAsync(
        IQueryable<MotorcycleRoute> routes, int riderId, PageQuery page, CancellationToken ct) =>
        routes.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Select(SummaryFor(riderId)).ToPageAsync(page, ct);

    private Expression<Func<MotorcycleRoute, RouteSummary>> SummaryFor(int riderId)
    {
        var blocked = db.BlockedPeers(riderId);
        return x => new RouteSummary(
            x.Id, x.Name, x.RegionCategory.Name,
            new CategoryResponse(x.RegionId, x.RegionCategory.Kind, x.RegionCategory.Name, x.RegionCategory.IsActive), x.AuthorId, x.Author.DisplayName, x.Visibility,
            new CategoryResponse(x.StyleId, x.Style.Kind, x.Style.Name, x.Style.IsActive),
            new CategoryResponse(x.SurfaceId, x.Surface.Kind, x.Surface.Name, x.Surface.IsActive),
            new CategoryResponse(x.DifficultyId, x.Difficulty.Kind, x.Difficulty.Name, x.Difficulty.IsActive),
            x.DistanceMeters, x.DurationSeconds,
            x.Ratings.Count(y => y.Rider.IsActive && !blocked.Contains(y.RiderId)),
            x.Ratings.Where(y => y.Rider.IsActive && !blocked.Contains(y.RiderId)).Average(y => (double?)y.Stars),
            x.CreatedAt);
    }

    private static readonly Expression<Func<RouteRating, RouteRatingResponse>> ToRating =
        x => new RouteRatingResponse(x.RiderId, x.Rider.DisplayName, x.Stars, x.Review, x.UpdatedAt);
}
