using Motobuddy.Model.Requests;

namespace Motobuddy.Model.Responses;

public record GpxPreview(string? Name, PlannedPath Path);
public record RoadAlertResponse(int Id, int RiderId, string RiderName, string Kind, string Text, DateTime ExpiresAt);
public record WeatherForecast(string Source, DateTime ForecastAt, double TemperatureC, double PrecipitationMm, double WindKmh);
public record AttendanceResponse(int RiderId, string RiderName, bool Attended);
public record VerifiedReviewResponse(int RiderId, string RiderName, int Stars, string? Review, DateTime CreatedAt);
