namespace Motobuddy.Model.Responses;

public record AdminRider(int Id, string DisplayName, string Email, string Role, string Status, DateTime? SuspendedUntil, DateTime CreatedAt);
public record AdminContent(int Id, string Name, int AuthorId, string Author, string Status, DateTime CreatedAt, int Reports);
public record Metric(string Name, double Value, string Drilldown);
public record AnalyticsSummary(IReadOnlyList<Metric> Metrics, IReadOnlyList<Metric> Regions,
    IReadOnlyList<Metric> Categories, IReadOnlyList<Metric> UserGrowth);
