namespace Motobuddy.Services.Database;

public sealed class RecommendationFeedback
{
    public int RiderId { get; set; }
    public string Kind { get; set; } = "";
    public int ItemId { get; set; }
    public int RouteId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class RecommendationVersion
{
    public int Id { get; set; }
    public int RequestedBy { get; set; }
    public string Status { get; set; } = "Queued";
    public string? Failure { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public int InteractionCount { get; set; }
    public int TrainingPairs { get; set; }
    public int EvaluationPairs { get; set; }
    public int RiderCount { get; set; }
    public int RouteCount { get; set; }
    public double? Rmse { get; set; }
    public double? Mae { get; set; }
    public double? BaselineRmse { get; set; }
    public string? RiderIdsJson { get; set; }
    public string? RouteIdsJson { get; set; }
    public byte[]? ModelData { get; set; }
}

public sealed class RecommendationDeployment
{
    public int Id { get; set; }
    public int? VersionId { get; set; }
    public RecommendationVersion? Version { get; set; }
    public DateTime? ActivatedAt { get; set; }
}
