namespace Motobuddy.Model.Responses;

public record AdminRider(int Id, string DisplayName, string Email, string Role, string Status,
    DateTime? SuspendedUntil, DateTime CreatedAt, string? MotorcycleType, string? Interests, bool HasPhoto);
public record AdminContent(int Id, string Name, int AuthorId, string Author, string Status, DateTime CreatedAt, int Reports);
public record AdminReportTarget(string Title, string? Text);
public record AdminAuditResponse(string AdministratorName, string Action, string Reason, DateTime CreatedAt);
public record AdminReportResponse(int Id, int ReporterId, string ReporterName, string Target, int TargetId,
    string Reason, string? Description, string Status, int? MergedIntoId, DateTime CreatedAt);
public record ReportDetail(AdminReportResponse Report, AdminReportTarget? Content);
public record SettingResponse(string Key, string Value);
public record AnnouncementResponse(int Id, string Title, string Body, string Audience,
    DateTime StartsAt, DateTime? ExpiresAt, DateTime CreatedAt);
public record TicketSummary(int Id, string Title, string Category, string Priority, string Status, DateTime CreatedAt);
public record TicketResponse(int Id, string Title, string Description, string Category, string Priority, string Status,
    DateTime CreatedAt, string? AdministratorName);
public record TicketReplyResponse(string Text, bool Internal, DateTime CreatedAt);
public record TicketDetail(TicketResponse Ticket, IReadOnlyList<TicketReplyResponse> Replies, int Total);
public record AccountNoticeResponse(int Id, string Text, int? TicketId, DateTime CreatedAt);
public record Metric(string Name, double Value, string Drilldown, string? FilterKey = null, string? FilterValue = null);
public record AnalyticsSummary(IReadOnlyList<Metric> Metrics, IReadOnlyList<Metric> Regions,
    IReadOnlyList<Metric> Categories, IReadOnlyList<Metric> UserGrowth);
