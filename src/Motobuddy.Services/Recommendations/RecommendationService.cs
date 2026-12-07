using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;
using Motobuddy.Services.Services;

namespace Motobuddy.Services.Recommendations;

public sealed class RecommendationService(
    MotobuddyDbContext db, ModelCache models, AdminService admin, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<RecommendationDashboard> DashboardAsync(CancellationToken ct)
    {
        var active = await db.RecommendationDeployments.AsNoTracking().SingleAsync(ct);
        var versions = await db.RecommendationVersions.AsNoTracking().Where(x => x.Id == active.VersionId)
            .Select(ToVersion).ToListAsync(ct);
        versions.AddRange(await db.RecommendationVersions.AsNoTracking().Where(x => x.Id != active.VersionId)
            .OrderByDescending(x => x.Id).Select(ToVersion).ToListAsync(ct));
        return new(active.VersionId, active.ActivatedAt, versions);
    }

    public async Task<RecommendationVersionResponse> RequestAsync(int administrator, CancellationToken ct)
    {
        int id = 0;
        await admin.TransactionAsync(async () =>
        {
            if (await db.RecommendationVersions.AnyAsync(x => x.Status == "Queued" || x.Status == "Running", ct))
                throw ServiceException.Conflict("A model is already queued or training.");
            var version = new RecommendationVersion { RequestedBy = administrator, RequestedAt = Now };
            db.RecommendationVersions.Add(version);
            await db.SaveChangesAsync(ct);
            id = version.Id;
            admin.Audit(administrator, "recommendation", id, "Train", "Requested matrix factorization training.");
        }, ct);
        return await db.RecommendationVersions.AsNoTracking().Where(x => x.Id == id).Select(ToVersion).SingleAsync(ct);
    }

    public Task ActivateAsync(int administrator, int id, CancellationToken ct) =>
        admin.TransactionAsync(async () =>
        {
            var version = await db.RecommendationVersions.AsNoTracking().Where(x => x.Id == id)
                .Select(x => new { x.Status, x.Rmse, x.Mae, x.BaselineRmse, x.EvaluationPairs, HasModel = x.ModelData != null })
                .SingleOrDefaultAsync(ct) ?? throw ServiceException.Missing("Model version not found.");
            if (version.Status != "Validated" || !version.HasModel || version.EvaluationPairs < 1
                || version.Rmse is not double rmse || !double.IsFinite(rmse)
                || version.Mae is not double mae || !double.IsFinite(mae)
                || version.BaselineRmse is not double baseline || !double.IsFinite(baseline))
                throw ServiceException.Conflict("Only trained models with complete evaluation metrics can be activated.");
            var active = await db.RecommendationDeployments.SingleAsync(ct);
            if (active.VersionId == id) return;
            active.VersionId = id;
            active.ActivatedAt = Now;
            admin.Audit(administrator, "recommendation", id, "Activate", "Activated a validated model version.");
        }, ct);

    public async Task<RecommendationsResponse> RecommendAsync(int riderId, int take, CancellationToken ct)
    {
        var now = Now;
        var deployment = await db.RecommendationDeployments.AsNoTracking().Select(x => x.VersionId).SingleAsync(ct);
        var dismissed = db.RecommendationFeedback.Where(x => x.RiderId == riderId);
        var blocked = db.BlockedPeers(riderId);
        var candidates = db.VisibleRoutes(riderId).Where(x => x.Visibility == RouteVisibility.Public
            && !dismissed.Any(f => f.Kind == "route" && f.ItemId == x.Id));
        var attendance = db.Participations.Where(x => x.RiderId == riderId && x.Attended && !x.Ride.IsHidden);
        var routes = await candidates.AsNoTracking().Select(x => new Candidate(
            x.Id, x.Name, x.Region, x.DistanceMeters, x.PublishedAt ?? x.CreatedAt, x.AuthorId == riderId,
            x.Ratings.Where(r => r.Rider.IsActive && !blocked.Contains(r.RiderId)).Average(r => (double?)r.Stars),
            x.Ratings.Count(r => r.Rider.IsActive && !blocked.Contains(r.RiderId)),
            x.Favorites.Count(f => f.Rider.IsActive && !blocked.Contains(f.RiderId)),
            x.Ratings.Any(r => r.RiderId == riderId) || x.Favorites.Any(f => f.RiderId == riderId)
                || db.Reactions.Any(r => r.RiderId == riderId && r.RouteId == x.Id)
                || attendance.Any(p => p.Ride.RouteId == x.Id))).ToListAsync(ct);
        var byId = routes.ToDictionary(x => x.Id);
        var model = deployment is int id ? await models.GetAsync(db, id, ct) : null;
        var scores = model?.Recommend(riderId, byId.Keys) ?? [];
        bool Personalized(int id) => scores.ContainsKey(id);
        double Score(Candidate route) => scores.TryGetValue(route.Id, out var predicted) ? predicted : Popularity(route);
        var recommendedRoutes = routes.Where(x => !x.IsOwn && !x.Interacted).OrderByDescending(x => Personalized(x.Id))
            .ThenByDescending(Score).ThenByDescending(x => x.PublishedAt).ThenBy(x => x.Id)
            .Take(take).Select(x => MakeItem(x, scores)).ToList();

        var rides = await db.VisibleRides(riderId).AsNoTracking().Where(x =>
            x.Status == RideStatus.Scheduled && x.StartsAt > now && x.OrganizerId != riderId
            && candidates.Any(route => route.Id == x.RouteId)
            && !dismissed.Any(f => f.Kind == "ride" && f.ItemId == x.Id)
            && !x.Participants.Any(p => p.RiderId == riderId
                && (p.Status == ParticipationStatus.Accepted || p.Status == ParticipationStatus.Pending
                    || p.Status == ParticipationStatus.Removed)))
            .Select(x => new { x.Id, x.Title, x.RouteId, x.StartsAt, x.MeetingPlace,
                PlacesLeft = x.Capacity - x.Participants.Count(p => p.Status == ParticipationStatus.Accepted) })
            .Where(x => x.PlacesLeft > 0).ToListAsync(ct);
        var recommendedRides = rides.Where(x => byId.ContainsKey(x.RouteId))
            .OrderByDescending(x => Personalized(x.RouteId)).ThenByDescending(x => Score(byId[x.RouteId]))
            .ThenBy(x => x.StartsAt).ThenBy(x => x.Id).Take(take)
            .Select(x => MakeItem(byId[x.RouteId], scores, x.Id, x.Title, x.StartsAt, x.MeetingPlace, x.PlacesLeft)).ToList();
        return new(deployment, recommendedRoutes, recommendedRides);
    }

    public async Task DismissAsync(int riderId, string kind, int id, CancellationToken ct)
    {
        if (await db.RecommendationFeedback.AnyAsync(x => x.RiderId == riderId && x.Kind == kind && x.ItemId == id, ct))
            return;
        var routeId = kind switch
        {
            "route" => await db.VisibleRoutes(riderId).Where(x => x.Id == id && x.Visibility == RouteVisibility.Public)
                .Select(x => (int?)x.Id).SingleOrDefaultAsync(ct),
            "ride" => await db.VisibleRides(riderId).Where(x => x.Id == id && x.Route.Visibility == RouteVisibility.Public)
                .Select(x => (int?)x.RouteId).SingleOrDefaultAsync(ct),
            _ => throw ServiceException.Invalid("Choose a route or ride recommendation.")
        };
        if (routeId == null) throw ServiceException.Missing("Recommendation is unavailable.");
        db.RecommendationFeedback.Add(new RecommendationFeedback
        {
            RiderId = riderId, Kind = kind, ItemId = id, RouteId = routeId.Value, CreatedAt = Now
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation()) { /* Already dismissed. */ }
    }

    private static double Popularity(Candidate route) =>
        ((route.Average ?? 0) * route.Ratings + 9) / (route.Ratings + 3) + Math.Log(1 + route.Favorites) / 5;

    private static RecommendationItem MakeItem(Candidate route, Dictionary<int, double> scores, int? rideId = null,
        string? rideTitle = null, DateTime? startsAt = null, string? meetingPlace = null, int? placesLeft = null)
    {
        var personalized = scores.TryGetValue(route.Id, out var score);
        var explanation = personalized
            ? "The model estimated interest from your route interactions and similar patterns across riders."
            : "Ranked using public ratings, favorites, and recency while personalized evidence is unavailable.";
        if (rideId != null) explanation += " This ride uses that route and has spaces available.";
        return new(rideId == null ? "route" : "ride", rideId ?? route.Id, route.Id, rideTitle ?? route.Name,
            route.Region, route.DistanceMeters, startsAt, meetingPlace, placesLeft,
            personalized ? "model" : "popular", explanation, personalized ? Math.Round(score, 2) : null);
    }

    private sealed record Candidate(int Id, string Name, string Region, double DistanceMeters, DateTime PublishedAt,
        bool IsOwn, double? Average, int Ratings, int Favorites, bool Interacted);

    private static readonly Expression<Func<RecommendationVersion, RecommendationVersionResponse>> ToVersion = x =>
        new RecommendationVersionResponse(x.Id, x.RequestedBy, x.Status, x.Failure, x.RequestedAt, x.StartedAt,
            x.FinishedAt, x.InteractionCount, x.TrainingPairs, x.EvaluationPairs, x.RiderCount, x.RouteCount, x.Rmse,
            x.Mae, x.BaselineRmse);
}
