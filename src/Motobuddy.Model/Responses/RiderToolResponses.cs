using Motobuddy.Model.Requests;

namespace Motobuddy.Model.Responses;

public record GpxPreview(string? Name, PlannedPath Path);
public record RoadAlertResponse(int Id, int RiderId, string RiderName, string Kind, string Text, DateTime ExpiresAt);
public record WeatherForecast(string Source, DateTime ForecastAt, double TemperatureC, double PrecipitationMm, double WindKmh);
public record AttendanceResponse(int RiderId, string RiderName, bool Attended);
public record VerifiedReviewResponse(int RiderId, string RiderName, int Stars, string? Review, DateTime CreatedAt);
public record SavedSearchResponse(int Id, string Kind, string Label, string? Name, string? Region,
    int? StyleId, int? SurfaceId, int? DifficultyId, double? MinKm, double? MaxKm, double? MinRating,
    RidePace? Pace, bool HasSpace);
public record PreferencesResponse(bool RideRegistration, bool RideChanges, bool Messages, bool SavedSearches, bool Announcements);
public record FeatureNoticeResponse(int Id, int? RouteId, int? RideId, int? PeerId,
    string Kind, string Title, string Text, bool IsRead, DateTime CreatedAt);
