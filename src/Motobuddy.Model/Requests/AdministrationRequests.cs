using System.ComponentModel.DataAnnotations;

namespace Motobuddy.Model.Requests;

public record AccountAction([Required] string Action,
    [Required, StringLength(500)] string Reason, [Required, StringLength(1000)] string Note, DateTimeOffset? Until);
public record ModerationAction([Required] string Action, [Required, StringLength(1000)] string Reason);
public record FileReport([Required, StringLength(30)] string Target, [Range(1, int.MaxValue)] int TargetId,
    [Required, StringLength(500)] string Reason, [StringLength(1000)] string? Description);
public record ReportDecision([Required] string Action, [Required, StringLength(1000)] string Reason, int? MergeIntoId,
    DateTimeOffset? Until);
public record OpenTicket([Required, StringLength(120)] string Title,
    [Required, StringLength(4000)] string Description, [Range(1, int.MaxValue)] int CategoryId);
public record UpdateTicket([Required] string Status, [Required] string Priority, bool AssignToMe,
    [StringLength(4000)] string? Reply, [StringLength(4000)] string? InternalNote,
    [StringLength(1000)] string? Resolution);
public record PublishAnnouncement([Required, StringLength(120)] string Title,
    [Required, StringLength(5000)] string Body, [Required] string Audience,
    DateTimeOffset StartsAt, DateTimeOffset? ExpiresAt);
public record UpdateSetting([Required, StringLength(1000)] string Value);

public sealed class AdminFilter : PageQuery
{
    [StringLength(120)] public string? Search { get; set; }
    [StringLength(30)] public string? Status { get; set; }
    public int? AuthorId { get; set; }
    public int? CategoryId { get; set; }
    [Range(1, int.MaxValue)] public int? SameTargetAs { get; set; }
    [StringLength(80)] public string? Region { get; set; }
    [StringLength(80)] public string? CategoryName { get; set; }
    [Range(0, int.MaxValue)] public int? MinReports { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
}
