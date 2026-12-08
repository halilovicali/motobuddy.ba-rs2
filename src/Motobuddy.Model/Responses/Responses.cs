using Motobuddy.Model.Requests;

namespace Motobuddy.Model.Responses;

public record PageResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public record Profile(
    int Id, string Email, string DisplayName, string? MotorcycleType, string? Interests, UserRole Role, bool HasPhoto);

public record RiderSummary(int Id, string DisplayName, string? MotorcycleType, string? Interests, bool HasPhoto);

public record TokenResponse(string AccessToken, DateTimeOffset ExpiresAt, Profile Profile);
public record CategoryResponse(int Id, CategoryKind Kind, string Name, bool IsActive);
public record PlannedPath(RoutePoint[] Waypoints, RoutePoint[] Geometry, double DistanceMeters, double DurationSeconds);

public record RouteSummary(
    int Id, string Name, string Region, CategoryResponse RegionCategory, int AuthorId, string AuthorName, RouteVisibility Visibility,
    CategoryResponse Style, CategoryResponse Surface, CategoryResponse Difficulty,
    double DistanceMeters, double DurationSeconds, int RatingCount, double? AverageRating, DateTime CreatedAt);

public record RouteRatingResponse(
    int RiderId, string RiderName, int Stars, string? Review, DateTime UpdatedAt);

public record RouteDetails(
    RouteSummary Route, string? Description, PlannedPath Path, bool IsFavorite,
    RouteRatingResponse? MyRating, IReadOnlyList<RideSummary> UpcomingRides, int? SourceRouteId);

public record RideSummary(
    int Id, int? RouteId, string Title, int OrganizerId, string OrganizerName, DateTime StartsAt,
    string MeetingPlace, RidePace Pace, int Capacity, int AcceptedCount, RideApproval Approval, RideStatus Status);

public record RideDetails(RideSummary Ride, ParticipationStatus? MyParticipation, bool Attended, bool HasReviewed);

public record ParticipantResponse(int RiderId, string RiderName, ParticipationStatus Status, DateTime UpdatedAt, string? DecisionReason);
public record ParticipationEventResponse(string Actor, ParticipationStatus Status, string? Reason, DateTime CreatedAt);

public record NotificationResponse(int Id, string Type, int RideId, bool IsRead, DateTime CreatedAt,
    string Title, string Text);
