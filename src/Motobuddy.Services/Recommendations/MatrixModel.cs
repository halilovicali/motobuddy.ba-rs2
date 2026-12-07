using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers;

namespace Motobuddy.Services.Recommendations;

internal sealed class MatrixInteraction
{
    public int RiderId { get; set; }
    public int RouteId { get; set; }
    public float Label { get; set; }
}

internal sealed class MatrixScore
{
    public int RouteId { get; set; }
    public float Label { get; set; }
    public float Score { get; set; }
}

internal sealed class MatrixModel(MLContext ml, ITransformer model, HashSet<int> riders, HashSet<int> routes)
{
    public static MatrixModel Fit(IReadOnlyList<MatrixInteraction> interactions)
    {
        var ml = new MLContext(seed: 220319);
        var riderIds = interactions.Select(x => x.RiderId).ToHashSet();
        var routeIds = interactions.Select(x => x.RouteId).ToHashSet();
        var input = ml.Data.LoadFromEnumerable(interactions);
        var pipeline = ml.Transforms.Conversion.MapValueToKey("RiderKey", nameof(MatrixInteraction.RiderId))
            .Append(ml.Transforms.Conversion.MapValueToKey("RouteKey", nameof(MatrixInteraction.RouteId)))
            .Append(ml.Recommendation().Trainers.MatrixFactorization(new MatrixFactorizationTrainer.Options
            {
                MatrixRowIndexColumnName = "RiderKey",
                MatrixColumnIndexColumnName = "RouteKey",
                LabelColumnName = nameof(MatrixInteraction.Label),
                ApproximationRank = Math.Min(8, Math.Min(riderIds.Count, routeIds.Count)),
                NumberOfIterations = 40,
                NumberOfThreads = 1,
                LearningRate = 0.08,
                Quiet = true
            }));
        return new(ml, pipeline.Fit(input), riderIds, routeIds);
    }

    public static MatrixModel Load(byte[] data, HashSet<int> riderIds, HashSet<int> routeIds)
    {
        var ml = new MLContext(seed: 220319);
        using var stream = new MemoryStream(data, writable: false);
        return new(ml, ml.Model.Load(stream, out _), riderIds, routeIds);
    }

    public byte[] Save()
    {
        using var stream = new MemoryStream();
        ml.Model.Save(model, ml.Data.LoadFromEnumerable(Array.Empty<MatrixInteraction>()).Schema, stream);
        return stream.ToArray();
    }

    public IEnumerable<MatrixScore> Score(IEnumerable<MatrixInteraction> input) =>
        ml.Data.CreateEnumerable<MatrixScore>(model.Transform(ml.Data.LoadFromEnumerable(input)), reuseRowObject: false);

    public Dictionary<int, double> Recommend(int riderId, IEnumerable<int> candidates)
    {
        if (!riders.Contains(riderId)) return [];
        var known = candidates.Where(routes.Contains).Select(id => new MatrixInteraction { RiderId = riderId, RouteId = id }).ToArray();
        return known.Length == 0 ? [] : Score(known).Where(x => float.IsFinite(x.Score))
            .ToDictionary(x => x.RouteId, x => Math.Clamp((double)x.Score, 1, 5));
    }
}
