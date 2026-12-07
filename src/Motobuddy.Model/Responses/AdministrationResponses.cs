namespace Motobuddy.Model.Responses;

public record AdminRider(int Id, string DisplayName, string Email, string Role, string Status,
    DateTime? SuspendedUntil, DateTime CreatedAt, string? MotorcycleType, string? Interests);
public record AdminContent(int Id, string Name, int AuthorId, string Author, string Status, DateTime CreatedAt, int Reports);
public record AdminReportTarget(string Title, string? Text);
public record Metric(string Name, double Value, string Drilldown, string? FilterKey = null, string? FilterValue = null);
public record AnalyticsSummary(IReadOnlyList<Metric> Metrics, IReadOnlyList<Metric> Regions,
    IReadOnlyList<Metric> Categories, IReadOnlyList<Metric> UserGrowth);
