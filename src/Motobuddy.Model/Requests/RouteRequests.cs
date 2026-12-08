using System.ComponentModel.DataAnnotations;

namespace Motobuddy.Model.Requests;

public record RoutePoint(
    [Range(-90d, 90d)] double Latitude,
    [Range(-180d, 180d)] double Longitude);

public record RoutePlanRequest(
    [Required, MinLength(2), MaxLength(25)] RoutePoint[] Waypoints);

public record RouteRequest(
    [Required, StringLength(100)] string Name,
    [Range(1, int.MaxValue)] int RegionId,
    [StringLength(2000)] string? Description,
    [Range(1, int.MaxValue)] int StyleId,
    [Range(1, int.MaxValue)] int SurfaceId,
    [Range(1, int.MaxValue)] int DifficultyId,
    [EnumDataType(typeof(RouteVisibility))] RouteVisibility Visibility,
    [Required, MinLength(2), MaxLength(25)] RoutePoint[] Waypoints);

public class PageQuery
{
    [Range(1, 1000000)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 20;
}

public sealed class SearchPage : PageQuery
{
    [StringLength(100)] public string? Search { get; set; }
}

public sealed class RouteSearch : PageQuery
{
    [StringLength(100)] public string? Name { get; set; }
    [StringLength(80)] public string? Region { get; set; }
    [Range(1, int.MaxValue)] public int? RegionId { get; set; }
    [Range(1, int.MaxValue)] public int? StyleId { get; set; }
    [Range(1, int.MaxValue)] public int? SurfaceId { get; set; }
    [Range(1, int.MaxValue)] public int? DifficultyId { get; set; }
    [Range(0, 50000)] public double? MinKm { get; set; }
    [Range(0, 50000)] public double? MaxKm { get; set; }
    [Range(1, 5)] public double? MinRating { get; set; }
}

public record RouteRatingRequest(
    [Range(1, 5)] int Stars,
    [StringLength(1000)] string? Review);
