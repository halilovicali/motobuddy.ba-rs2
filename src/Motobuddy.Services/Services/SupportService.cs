using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class SupportService(MotobuddyDbContext db, AdminService admin, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<PageResult<SupportTicket>> TicketsAsync(int? riderId, AdminFilter filter, CancellationToken ct) =>
        AdminService.Dates(db.Tickets.AsNoTracking().Where(x => (riderId == null || x.RiderId == riderId)
            && (filter.Status == null || (filter.Status == "Unresolved" ? x.Status != "Resolved" : x.Status == filter.Status))
            && (filter.Search == null || x.Title.Contains(filter.Search) || x.Category.Contains(filter.Search))),
            x => x.CreatedAt, filter).OrderByDescending(x => x.Id).ToPageAsync(filter, ct);

    public async Task<object> TicketAsync(int id, int? riderId, CancellationToken ct)
    {
        var ticket = await db.Tickets.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && (riderId == null || x.RiderId == riderId), ct)
            ?? throw ServiceException.Missing("Ticket not found.");
        var replies = await db.TicketReplies.AsNoTracking().Where(x => x.TicketId == id && (riderId == null || !x.Internal))
            .OrderBy(x => x.Id).ToListAsync(ct);
        return new { Ticket = ticket, Replies = replies };
    }

    public async Task<SupportTicket> OpenAsync(int riderId, OpenTicket request, CancellationToken ct)
    {
        var ticket = new SupportTicket { RiderId = riderId, Title = request.Title.Trim(), Description = request.Description.Trim(),
            Category = request.Category.Trim(), CreatedAt = Now };
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        return ticket;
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
                admin.Notice(ticket.RiderId, $"Support ticket #{id}: {status}."
                    + (string.IsNullOrEmpty(reply) ? "" : " A reply is available."), id);
            ticket.Status = status;
            admin.Audit(administrator, "ticket", id, status, resolution ?? "");
        }, ct);

    public Task<PageResult<AccountNotice>> NoticesAsync(int riderId, PageQuery page, CancellationToken ct) =>
        db.AccountNotices.AsNoTracking().Where(x => x.RiderId == riderId)
            .OrderByDescending(x => x.Id).ToPageAsync(page, ct);

    public async Task<IReadOnlyList<Announcement>> AnnouncementsAsync(UserRole? role, int? riderId, CancellationToken ct)
    {
        var now = Now;
        var query = db.Announcements.AsNoTracking();
        if (role != null)
        {
            if (await db.Preferences.AnyAsync(x => x.RiderId == riderId && !x.Announcements, ct))
                return [];
            var audience = role == UserRole.Administrator ? "Administrators" : "Riders";
            query = query.Where(x => (x.Audience == "All" || x.Audience == audience)
                && x.StartsAt <= now && (x.ExpiresAt == null || x.ExpiresAt > now));
        }
        return await query.OrderByDescending(x => x.StartsAt).ThenByDescending(x => x.Id).ToListAsync(ct);
    }

    public Announcement Preview(PublishAnnouncement request)
    {
        var starts = request.StartsAt.UtcDateTime;
        var ends = request.ExpiresAt?.UtcDateTime;
        if (starts == default || ends <= starts)
            throw ServiceException.Invalid("Set a start date and an optional expiry after the start.");
        return new Announcement { Title = request.Title.Trim(), Body = request.Body.Trim(),
            Audience = AdminService.OneOf(request.Audience, "All", "Riders", "Administrators"),
            StartsAt = starts, ExpiresAt = ends, CreatedAt = Now };
    }

    public async Task<Announcement> PublishAsync(int administrator, PublishAnnouncement request, CancellationToken ct)
    {
        var announcement = Preview(request);
        db.Announcements.Add(announcement);
        await db.SaveChangesAsync(ct);
        return announcement;
    }

    private void AddReply(int id, int administrator, string? text, bool internalNote)
    {
        if (!string.IsNullOrEmpty(text))
            db.TicketReplies.Add(new SupportReply { TicketId = id, AuthorId = administrator, Text = text,
                Internal = internalNote, CreatedAt = Now });
    }
}
