namespace Motobuddy.Services.Database;

public sealed class AdminAudit
{
    public int Id { get; set; }
    public int AdministratorId { get; set; }
    public string Target { get; set; } = "";
    public int TargetId { get; set; }
    public string Action { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public sealed class ContentReport
{
    public int Id { get; set; }
    public int ReporterId { get; set; }
    public Rider Reporter { get; set; } = null!;
    public string Target { get; set; } = "";
    public int TargetId { get; set; }
    public string Reason { get; set; } = "";
    public string? Description { get; set; }
    public string Status { get; set; } = "Open";
    public int? MergedIntoId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class SupportTicket
{
    public int Id { get; set; }
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
    public int? AdministratorId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public string Priority { get; set; } = "Normal";
    public string Status { get; set; } = "Open";
    public DateTime CreatedAt { get; set; }
}

public sealed class SupportReply
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public int AuthorId { get; set; }
    public string Text { get; set; } = "";
    public bool Internal { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class Announcement
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Audience { get; set; } = "All";
    public DateTime StartsAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class AccountNotice
{
    public int Id { get; set; }
    public int RiderId { get; set; }
    public string Text { get; set; } = "";
    public int? TicketId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class PlatformSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}
