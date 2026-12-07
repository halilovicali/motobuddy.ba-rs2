using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Recommendations;

internal sealed class RecommendationTraining(MotobuddyDbContext db)
{
    public async Task TrainAsync(RecommendationVersion version, CancellationToken ct)
    {
        var publicRoutes = db.Routes.Where(x => x.Visibility == RouteVisibility.Public && !x.IsHidden && x.Author.IsActive);
        var available = from route in publicRoutes
                        select new { route.Id, route.AuthorId };
        var active = db.Riders.Where(x => x.IsActive).Select(x => x.Id);
        var ratings = db.Ratings.Select(x => new Signal { RiderId = x.RiderId, RouteId = x.RouteId, Label = x.Stars, Weight = 4 });
        var favorites = db.Favorites.Select(x => new Signal { RiderId = x.RiderId, RouteId = x.RouteId, Label = 4, Weight = 1 });
        var routeLikes = db.Reactions.Where(x => x.RouteId != null)
            .Select(x => new Signal { RiderId = x.RiderId, RouteId = x.RouteId!.Value, Label = 4, Weight = 1 });
        var rideLikes = db.Reactions.Where(x => x.RideId != null && !x.Ride!.IsHidden)
            .Select(x => new Signal { RiderId = x.RiderId, RouteId = x.Ride!.RouteId, Label = 4, Weight = 1 });
        var attendance = db.Participations.Where(x => x.Attended && x.Ride.Status == RideStatus.Completed && !x.Ride.IsHidden)
            .Select(x => new Signal { RiderId = x.RiderId, RouteId = x.Ride.RouteId, Label = 5, Weight = 3 });
        var reviews = db.VerifiedReviews.Where(x => x.Ride.Status == RideStatus.Completed && !x.Ride.IsHidden)
            .Select(x => new Signal { RiderId = x.RiderId, RouteId = x.Ride.RouteId, Label = x.Stars, Weight = 5 });
        var feedback = db.RecommendationFeedback.Select(x => new Signal { RiderId = x.RiderId, RouteId = x.RouteId, Label = 1, Weight = x.Kind == "route" ? 5 : 1 });

        var all = ratings.Concat(favorites).Concat(routeLikes).Concat(rideLikes).Concat(attendance).Concat(reviews).Concat(feedback);
        // Filter current visibility and blocks before materializing signals.
        var signals = await (from signal in all
                             join route in available on signal.RouteId equals route.Id
                             where active.Contains(signal.RiderId)
                                && !db.Blocks.Any(x => x.BlockerId == signal.RiderId && x.BlockedId == route.AuthorId
                                    || x.BlockedId == signal.RiderId && x.BlockerId == route.AuthorId)
                             select signal).ToListAsync(ct);

        version.InteractionCount = signals.Count;
        var pairs = signals.GroupBy(x => (x.RiderId, x.RouteId)).Select(group => new MatrixInteraction
        {
            RiderId = group.Key.RiderId,
            RouteId = group.Key.RouteId,
            Label = (float)group.Sum(x => x.Label * x.Weight) / group.Sum(x => x.Weight)
        }).OrderBy(x => x.RiderId).ThenBy(x => x.RouteId).ToArray();
        var riders = pairs.Select(x => x.RiderId).Distinct().ToArray();
        var routes = pairs.Select(x => x.RouteId).Distinct().ToArray();
        version.RiderCount = riders.Length;
        version.RouteCount = routes.Length;
        if (riders.Length < 2 || routes.Length < 2)
        {
            Fail(version, "At least two riders and two routes are needed to train a model.");
            return;
        }

        var (training, evaluation) = Holdout(pairs);
        version.TrainingPairs = training.Count;
        version.EvaluationPairs = evaluation.Count;
        if (evaluation.Count == 0)
        {
            Fail(version, "More overlapping rider–route interactions are needed for a valid holdout evaluation.");
            return;
        }

        ct.ThrowIfCancellationRequested();
        var scores = MatrixModel.Fit(training).Score(evaluation).ToArray();
        if (scores.Length != evaluation.Count || scores.Any(x => !float.IsFinite(x.Score)))
        {
            Fail(version, "Evaluation could not produce finite predictions for every held-out interaction.");
            return;
        }
        var baseline = training.Average(x => (double)x.Label);
        version.Rmse = Math.Sqrt(scores.Average(x => Math.Pow(Math.Clamp(x.Score, 1, 5) - x.Label, 2)));
        version.Mae = scores.Average(x => Math.Abs((double)Math.Clamp(x.Score, 1, 5) - x.Label));
        version.BaselineRmse = Math.Sqrt(evaluation.Average(x => Math.Pow(baseline - x.Label, 2)));

        ct.ThrowIfCancellationRequested();
        version.ModelData = MatrixModel.Fit(pairs).Save();
        version.RiderIdsJson = JsonSerializer.Serialize(riders);
        version.RouteIdsJson = JsonSerializer.Serialize(routes);
        version.Status = "Validated";
    }

    private static (List<MatrixInteraction> Training, List<MatrixInteraction> Evaluation) Holdout(MatrixInteraction[] pairs)
    {
        var remainingRiders = pairs.GroupBy(x => x.RiderId).ToDictionary(x => x.Key, x => x.Count());
        var remainingRoutes = pairs.GroupBy(x => x.RouteId).ToDictionary(x => x.Key, x => x.Count());
        var order = pairs.ToArray();
        new Random(220319).Shuffle(order);
        var target = Math.Max(1, pairs.Length / 5);
        var training = new List<MatrixInteraction>();
        var evaluation = new List<MatrixInteraction>();
        foreach (var pair in order)
        {
            if (evaluation.Count < target && remainingRiders[pair.RiderId] > 1 && remainingRoutes[pair.RouteId] > 1)
            {
                evaluation.Add(pair);
                remainingRiders[pair.RiderId]--;
                remainingRoutes[pair.RouteId]--;
            }
            else training.Add(pair);
        }
        return (training, evaluation);
    }

    private static void Fail(RecommendationVersion version, string reason)
    {
        version.Status = "Failed";
        version.Failure = reason;
    }

    private sealed class Signal
    {
        public int RiderId { get; init; }
        public int RouteId { get; init; }
        public int Label { get; init; }
        public int Weight { get; init; }
    }
}
