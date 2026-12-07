using System.ComponentModel.DataAnnotations;

namespace Motobuddy.Model.Requests;

public class RideSearch : PageQuery
{
    [StringLength(100)] public string? Name { get; set; }
    [StringLength(80)] public string? Region { get; set; }
    public RidePace? Pace { get; set; }
    public bool HasSpace { get; set; }
}

public record SavedSearchRequest([Required, StringLength(60)] string Label,
    [Required, StringLength(10)] string Kind,
    [StringLength(100)] string? Name, [StringLength(80)] string? Region,
    [Range(1, int.MaxValue)] int? StyleId, [Range(1, int.MaxValue)] int? SurfaceId,
    [Range(1, int.MaxValue)] int? DifficultyId, [Range(0, 50000)] double? MinKm,
    [Range(0, 50000)] double? MaxKm, [Range(1, 5)] double? MinRating, RidePace? Pace, bool HasSpace);

public record PreferencesRequest(
    [property: System.Text.Json.Serialization.JsonRequired] bool RideRegistration,
    [property: System.Text.Json.Serialization.JsonRequired] bool RideChanges,
    [property: System.Text.Json.Serialization.JsonRequired] bool Messages,
    [property: System.Text.Json.Serialization.JsonRequired] bool SavedSearches,
    [property: System.Text.Json.Serialization.JsonRequired] bool Announcements);

public record RoadAlertRequest([Required] string Kind, [Required, StringLength(1000)] string Text, DateTimeOffset ExpiresAt);
public record AttendanceRequest([Required, MaxLength(100)] int[] AttendedRiderIds);

public record GpxRequest([Required, StringLength(2000000)] string Gpx);
public record GpxImportRequest([Required, StringLength(2000000)] string Gpx, [Required] RouteRequest Route);
