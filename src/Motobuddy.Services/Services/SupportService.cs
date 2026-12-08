using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class SupportService(MotobuddyDbContext db, AdminService admin, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<PageResult<TicketSummary>> TicketsAsync(int? riderId, AdminFilter filter, CancellationToken ct) =>
        AdminService.Dates(db.Tickets.AsNoTracking().Where(x => (riderId == null || x.RiderId == riderId)
            && (filter.Status == null || (filter.Status == "Unresolved" ? x.Status != "Resolved" : x.Status == filter.Status))
            && (filter.Search == null || x.Title.Contains(filter.Search) || x.Category.Name.Contains(filter.Search))),
            x => x.CreatedAt, filter).OrderByDescending(x => x.Id)
            .Select(x => new TicketSummary(x.Id, x.Title, x.Category.Name, x.Priority, x.Status, x.CreatedAt))
            .ToPageAsync(filter, ct);

    public async Task<TicketDetail> TicketAsync(int id, int? riderId, PageQuery page, CancellationToken ct)
    {
        var ticket = await db.Tickets.AsNoTracking().Where(x => x.Id == id && (riderId == null || x.RiderId == riderId))
            .Select(x => new TicketResponse(x.Id, x.Title, x.Description, x.Category.Name, x.Priority, x.Status, x.CreatedAt,
                riderId == null ? db.Riders.Where(r => r.Id == x.AdministratorId).Select(r => r.DisplayName).FirstOrDefault() : null))
            .SingleOrDefaultAsync(ct)
            ?? throw ServiceException.Missing("Ticket not found.");
        var replies = await db.TicketReplies.AsNoTracking().Where(x => x.TicketId == id && (riderId == null || !x.Internal))
            .OrderBy(x => x.Id).Select(x => new TicketReplyResponse(x.Text, x.Internal, x.CreatedAt)).ToPageAsync(page, ct);
        return new(ticket, replies.Items, replies.Total);
    }

    public async Task<TicketSummary> OpenAsync(int riderId, OpenTicket request, CancellationToken ct)
    {
        var category = await db.Categories.AsNoTracking()
            .Where(x => x.Id == request.CategoryId && x.Kind == CategoryKind.SupportTopic && x.IsActive)
            .Select(x => x.Name).SingleOrDefaultAsync(ct)
            ?? throw ServiceException.Invalid("Choose an active support topic.");
        var ticket = new SupportTicket { RiderId = riderId, Title = request.Title.Trim(), Description = request.Description.Trim(),
            CategoryId = request.CategoryId, CreatedAt = Now };
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        return new(ticket.Id, ticket.Title, category, ticket.Priority, ticket.Status, ticket.CreatedAt);
    }

    public Task UpdateAsync(int administrator, int id, UpdateTicket request, CancellationToken ct) =>
        admin.TransactionAsync(async () =>
        {
            var ticket = await db.Tickets.FindAsync([id], ct) ?? throw ServiceException.Missing("Ticket not found.");
            var status = AdminService.OneOf(request.Status, "Open", "InProgress", "Resolved");
            ticket.Priority = AdminService.OneOf(request.Priority, "Low", "Normal", "High", "Urgent");
            if (request.AssignToMe) ticket.AdministratorId = administrator;
            var reply = request.Reply?.Trim();
            var resolution = request.Resolution?.Trim();
            if (status == "Resolved" && string.IsNullOrEmpty(reply) && string.IsNullOrEmpty(resolution)
                && !await db.TicketReplies.AnyAsync(x => x.TicketId == id && !x.Internal, ct)
                && !await db.Audit.AnyAsync(x => x.Target == "ticket" && x.TargetId == id
                    && x.Action == "Resolved" && x.Reason != "", ct))
                throw ServiceException.Invalid("A reply or resolution explanation is required to resolve this ticket.");

            AddReply(id, administrator, reply, false);
            AddReply(id, administrator, request.InternalNote?.Trim(), true);
            AddReply(id, administrator, resolution, true);
            if (ticket.Status != status || !string.IsNullOrEmpty(reply))
                admin.Notice(ticket.RiderId, $"Support ticket \"{ticket.Title}\": {status}."
                    + (string.IsNullOrEmpty(reply) ? "" : " A reply is available."), id);
            ticket.Status = status;
            admin.Audit(administrator, "ticket", id, status, resolution ?? "");
        }, ct);

    public Task<PageResult<AccountNoticeResponse>> NoticesAsync(int riderId, PageQuery page, CancellationToken ct) =>
        db.AccountNotices.AsNoTracking().Where(x => x.RiderId == riderId)
            .OrderByDescending(x => x.Id).Select(x => new AccountNoticeResponse(x.Id, x.Text, x.TicketId, x.CreatedAt))
            .ToPageAsync(page, ct);

    public Task<PageResult<AnnouncementResponse>> AnnouncementsAsync(UserRole? role, int? riderId, SearchPage page, CancellationToken ct) =>
        AccessibleAnnouncements(role, riderId).Where(x => page.Search == null || x.Title.Contains(page.Search))
            .OrderByDescending(x => x.StartsAt).ThenByDescending(x => x.Id)
            .Select(x => new AnnouncementResponse(x.Id, x.Title, x.Body, x.Audience, x.StartsAt, x.ExpiresAt, x.CreatedAt))
            .ToPageAsync(page, ct);

    private IQueryable<Announcement> AccessibleAnnouncements(UserRole? role, int? riderId)
    {
        var now = Now;
        var audience = role == UserRole.Administrator ? "Administrators" : "Riders";
        return db.Announcements.AsNoTracking().Where(x => role == null
            || (x.Audience == "All" || x.Audience == audience)
                && x.StartsAt <= now && (x.ExpiresAt == null || x.ExpiresAt > now)
                && !db.Preferences.Any(p => p.RiderId == riderId && !p.Announcements));
    }

    public async Task<byte[]> AnnouncementImageAsync(int id, UserRole? role, int? riderId, CancellationToken ct)
    {
        var result = await AccessibleAnnouncements(role, riderId).Where(x => x.Id == id)
            .Select(x => new { Jpeg = db.AnnouncementImages.Where(image => image.AnnouncementId == x.Id)
                .Select(image => image.Jpeg).FirstOrDefault() }).SingleOrDefaultAsync(ct);
        if (result is null)
            throw ServiceException.Missing("Announcement image not available.");
        return result.Jpeg ?? ImageService.DefaultArtwork;
    }

    public AnnouncementResponse Preview(PublishAnnouncement request) =>
        ToAnnouncement(BuildAnnouncement(request));

    private Announcement BuildAnnouncement(PublishAnnouncement request)
    {
        var starts = request.StartsAt.UtcDateTime;
        var ends = request.ExpiresAt?.UtcDateTime;
        if (starts == default || ends <= starts)
            throw ServiceException.Invalid("Set a start date and an optional expiry after the start.");
        return new Announcement { Title = request.Title.Trim(), Body = request.Body.Trim(),
            Audience = AdminService.OneOf(request.Audience, "All", "Riders", "Administrators"),
            StartsAt = starts, ExpiresAt = ends, CreatedAt = Now };
    }

    public async Task<AnnouncementResponse> PublishAsync(PublishAnnouncement request, byte[]? jpeg, CancellationToken ct)
    {
        var announcement = BuildAnnouncement(request);
        db.Announcements.Add(announcement);
        if (jpeg != null)
            db.AnnouncementImages.Add(new AnnouncementImage { Announcement = announcement, Jpeg = jpeg });
        await db.SaveChangesAsync(ct);
        return ToAnnouncement(announcement);
    }

    private static AnnouncementResponse ToAnnouncement(Announcement x) =>
        new(x.Id, x.Title, x.Body, x.Audience, x.StartsAt, x.ExpiresAt, x.CreatedAt);

    private void AddReply(int id, int administrator, string? text, bool internalNote)
    {
        if (!string.IsNullOrEmpty(text))
            db.TicketReplies.Add(new SupportReply { TicketId = id, AuthorId = administrator, Text = text,
                Internal = internalNote, CreatedAt = Now });
    }
}
