namespace Motobuddy.Model.Responses;

public record RecommendationItem(string Kind, int Id, int RouteId, string Title, string Region,
    double DistanceMeters, DateTime? StartsAt, string? MeetingPlace, int? PlacesLeft,
    string Basis, string Explanation, double? PredictedInterest);
public record RecommendationsResponse(int? ModelVersion, IReadOnlyList<RecommendationItem> Routes,
    IReadOnlyList<RecommendationItem> Rides);
public record RecommendationVersionResponse(int Id, int RequestedBy, string Status, string? Failure,
    DateTime RequestedAt, DateTime? StartedAt, DateTime? FinishedAt, int InteractionCount,
    int TrainingPairs, int EvaluationPairs, int RiderCount, int RouteCount,
    double? Rmse, double? Mae, double? BaselineRmse);
public record RecommendationDashboard(int? ActiveVersion, DateTime? ActivatedAt,
    IReadOnlyList<RecommendationVersionResponse> Versions, int Total, int Page, int PageSize);
