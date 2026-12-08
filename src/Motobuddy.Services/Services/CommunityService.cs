using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class CommunityService(MotobuddyDbContext db, RiderToolsService tools, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<PageResult<CommunityRider>> SearchRidersAsync(int riderId, string? name, PageQuery page, CancellationToken ct)
    {
        var riders = VisiblePeers(riderId);
        if (!string.IsNullOrWhiteSpace(name))
        {
            var term = name.Trim().ToUpperInvariant();
            riders = riders.Where(x => x.DisplayName.ToUpper().Contains(term));
        }
        return ProjectRiders(riders.OrderBy(x => x.DisplayName).ThenBy(x => x.Id), riderId).ToPageAsync(page, ct);
    }

    public async Task<CommunityRider> GetRiderAsync(int riderId, int peerId, CancellationToken ct) =>
        await ProjectRiders(VisiblePeers(riderId).Where(x => x.Id == peerId), riderId).SingleOrDefaultAsync(ct)
            ?? throw ServiceException.Missing("Rider not available.");

    public Task<PageResult<BlockedRider>> BlockedAsync(int riderId, SearchPage page, CancellationToken ct) =>
        db.Blocks.AsNoTracking().Where(x => x.BlockerId == riderId
            && (page.Search == null || x.Blocked.DisplayName.Contains(page.Search)))
            .OrderBy(x => x.Blocked.DisplayName).ThenBy(x => x.BlockedId)
            .Select(x => new BlockedRider(x.BlockedId, x.Blocked.DisplayName)).ToPageAsync(page, ct);

    public Task FollowAsync(int riderId, int peerId, bool follow, CancellationToken ct) =>
        WriteAsync(async () =>
        {
            if (follow) await RequirePeerAsync(riderId, peerId, ct);
            var existing = await db.Follows.FindAsync([riderId, peerId], ct);
            if (follow && existing is null)
                db.Follows.Add(new RiderFollow { FollowerId = riderId, FollowedId = peerId });
            if (!follow && existing is not null)
                db.Follows.Remove(existing);
        }, ct);

    public Task BlockAsync(int riderId, int peerId, bool block, CancellationToken ct) =>
        WriteAsync(async () =>
        {
            if (riderId == peerId)
                throw ServiceException.Invalid("You cannot block yourself.");
            var existing = await db.Blocks.FindAsync([riderId, peerId], ct);
            if (!block)
            {
                if (existing is not null) db.Blocks.Remove(existing);
                return;
            }
            if (existing is not null) return;
            if (!await db.Riders.AnyAsync(x => x.Id == peerId && x.IsActive, ct))
                throw ServiceException.Missing("Rider not available.");

            db.Blocks.Add(new RiderBlock { BlockerId = riderId, BlockedId = peerId });
            await db.Follows.Where(x => x.FollowerId == riderId && x.FollowedId == peerId
                || x.FollowerId == peerId && x.FollowedId == riderId).ExecuteDeleteAsync(ct);
        }, ct);

    public async Task<CommunityFeed> FeedAsync(int riderId, CancellationToken ct)
    {
        var now = Now;
        var routes = db.VisibleRoutes(riderId).Where(x => x.Visibility == RouteVisibility.Public);
        var rides = db.VisibleRides(riderId).Where(x => x.Status == RideStatus.Scheduled && x.StartsAt > now);
        var follows = db.Follows.Where(x => x.FollowerId == riderId).Select(x => x.FollowedId);
        var followedRoutes = await RouteEntries(routes.Where(x => follows.Contains(x.AuthorId))).ToListAsync(ct);
        var followedRides = await RideEntries(rides.Where(x => follows.Contains(x.OrganizerId)), upcoming: false).ToListAsync(ct);
        var visibleRideIds = db.VisibleRides(riderId).Select(x => x.Id);
        var visibleRouteIds = routes.Select(x => x.Id);
        var followedComments = await db.Comments.AsNoTracking()
            .Where(x => !x.IsHidden && x.Rider.IsActive && follows.Contains(x.RiderId)
                && (x.RouteId != null && visibleRouteIds.Contains(x.RouteId.Value)
                    || x.RideId != null && visibleRideIds.Contains(x.RideId.Value)))
            .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(20)
            .Select(x => new FeedEntry(x.RouteId != null ? "route" : "ride", x.RouteId ?? x.RideId!.Value,
                "Commented on " + (x.RouteId != null ? x.Route!.Name : x.Ride!.Title),
                x.RiderId, x.Rider.DisplayName, x.CreatedAt)).ToListAsync(ct);
        var routeFeed = await RouteEntries(routes).ToListAsync(ct);
        var rideFeed = await RideEntries(rides, upcoming: true).ToListAsync(ct);
        return new(routeFeed, rideFeed, followedRoutes.Concat(followedRides).Concat(followedComments)
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Kind).ThenByDescending(x => x.Id).Take(20).ToList());
    }

    public async Task<DiscussionResponse> DiscussionAsync(
        int riderId, string kind, int id, PageQuery page, CancellationToken ct)
    {
        var target = Target.Parse(kind, id);
        await RequireContentAsync(riderId, target, ct);
        var blocked = db.BlockedPeers(riderId);
        var comments = await db.Comments.AsNoTracking()
            .Where(x => x.RouteId == target.RouteId && x.RideId == target.RideId && !x.IsHidden
                && x.Rider.IsActive && !blocked.Contains(x.RiderId))
            .OrderByDescending(x => x.Id)
            .Select(x => new CommentResponse(x.Id, x.RiderId, x.Rider.DisplayName, x.Text, x.CreatedAt))
            .ToPageAsync(page, ct);
        var reactions = Reactions(target).Where(x => x.Rider.IsActive && !blocked.Contains(x.RiderId));
        return new(await reactions.CountAsync(ct), await reactions.AnyAsync(x => x.RiderId == riderId, ct), comments);
    }

    public Task CommentAsync(int riderId, string kind, int id, CommentRequest request, CancellationToken ct) =>
        WriteAsync(async () =>
        {
            var target = Target.Parse(kind, id);
            await RequireContentAsync(riderId, target, ct);
            db.Comments.Add(new CommunityComment { RiderId = riderId, RouteId = target.RouteId, RideId = target.RideId,
                Text = request.Text.Trim(), CreatedAt = Now });
        }, ct);

    public Task DeleteCommentAsync(int riderId, string kind, int id, int commentId, CancellationToken ct) =>
        WriteAsync(async () =>
        {
            var target = Target.Parse(kind, id);
            await RequireContentAsync(riderId, target, ct);
            var comment = await db.Comments.SingleOrDefaultAsync(x => x.Id == commentId
                && x.RouteId == target.RouteId && x.RideId == target.RideId && x.RiderId == riderId, ct)
                ?? throw ServiceException.Missing("Comment not found.");
            comment.IsHidden = true;
        }, ct);

    public Task ReactAsync(int riderId, string kind, int id, bool react, CancellationToken ct) =>
        WriteAsync(async () =>
        {
            var target = Target.Parse(kind, id);
            await RequireContentAsync(riderId, target, ct);
            var existing = await Reactions(target).SingleOrDefaultAsync(x => x.RiderId == riderId, ct);
            if (react && existing is null)
                db.Reactions.Add(new CommunityReaction { RiderId = riderId, RouteId = target.RouteId, RideId = target.RideId });
            if (!react && existing is not null)
                db.Reactions.Remove(existing);
        }, ct);

    public Task<PageResult<ConversationResponse>> ConversationsAsync(int riderId, PageQuery page, CancellationToken ct)
    {
        var peers = DirectMessages(riderId)
            .Select(x => new { PeerId = x.SenderId == riderId ? x.RecipientId!.Value : x.SenderId, x.CreatedAt })
            .GroupBy(x => x.PeerId)
            .Select(x => new { RiderId = x.Key, Last = x.Max(y => y.CreatedAt) });
        return peers.Join(db.Riders, x => x.RiderId, x => x.Id, (thread, rider) => new { thread, rider })
            .OrderByDescending(x => x.thread.Last).ThenBy(x => x.rider.Id)
            .Select(x => new ConversationResponse(x.rider.Id, x.rider.DisplayName, x.thread.Last))
            .ToPageAsync(page, ct);
    }

    public async Task<PageResult<MessageResponse>> MessagesAsync(int riderId, string kind, int id, PageQuery page, CancellationToken ct)
    {
        var messages = await ThreadAsync(riderId, kind, id, ct);
        return await messages.AsNoTracking().OrderByDescending(x => x.Id)
            .Select(x => new MessageResponse(x.Id, x.SenderId, x.Sender.DisplayName, x.Text, x.CreatedAt))
            .ToPageAsync(page, ct);
    }

    public Task SendAsync(int riderId, string kind, int id, MessageRequest request, CancellationToken ct) =>
        WriteAsync(async () =>
        {
            await ThreadAsync(riderId, kind, id, ct);
            db.Messages.Add(new RiderMessage { SenderId = riderId, RecipientId = kind == "direct" ? id : null,
                RideId = kind == "ride" ? id : null, Text = request.Text.Trim(), CreatedAt = Now });
            await tools.MessageNoticesAsync(riderId, kind, id, ct);
        }, ct);

    public Task ReportAsync(int riderId, string kind, int id, int messageId, MessageReportRequest request, CancellationToken ct) =>
        WriteAsync(async () =>
        {
            var messages = await ThreadAsync(riderId, kind, id, ct);
            if (!await messages.AnyAsync(x => x.Id == messageId && x.SenderId != riderId, ct))
                throw ServiceException.Missing("Message not available.");
            await AddReportAsync(riderId, new FileReport("message", messageId, request.Reason, null), ct);
        }, ct);

    public Task FileReportAsync(int riderId, FileReport report, CancellationToken ct) =>
        WriteAsync(async () =>
        {
            switch (report.Target)
            {
                case "rider":
                    await RequirePeerAsync(riderId, report.TargetId, ct);
                    break;
                case "route":
                case "ride":
                    await RequireContentAsync(riderId, Target.Parse(report.Target, report.TargetId), ct);
                    break;
                case "roadAlert":
                    var alert = await db.RoadAlerts.AsNoTracking().SingleOrDefaultAsync(x =>
                        x.Id == report.TargetId && x.RiderId != riderId && !x.IsHidden && x.Rider.IsActive
                        && !db.BlockedPeers(riderId).Contains(x.RiderId), ct)
                        ?? throw ServiceException.Missing("Road alert not found.");
                    await RequireContentAsync(riderId, new Target(alert.RouteId, null), ct);
                    break;
                case "comment":
                    var comment = await db.Comments.AsNoTracking().SingleOrDefaultAsync(x =>
                        x.Id == report.TargetId && x.RiderId != riderId && !x.IsHidden && x.Rider.IsActive
                        && !db.BlockedPeers(riderId).Contains(x.RiderId), ct)
                        ?? throw ServiceException.Missing("Comment not found.");
                    await RequireContentAsync(riderId, new Target(comment.RouteId, comment.RideId), ct);
                    break;
                default:
                    throw ServiceException.Invalid("Choose a valid report target. Report messages from their conversation.");
            }
            await AddReportAsync(riderId, report, ct);
        }, ct);

    private async Task AddReportAsync(int riderId, FileReport request, CancellationToken ct)
    {
        if (await db.ContentReports.AnyAsync(x => x.ReporterId == riderId && x.Target == request.Target
            && x.TargetId == request.TargetId && x.Status == "Open", ct))
            throw ServiceException.Conflict("You already have an open report for this content.");
        db.ContentReports.Add(new ContentReport { ReporterId = riderId, Target = request.Target,
            TargetId = request.TargetId, Reason = request.Reason.Trim(), Description = request.Description?.Trim(),
            CreatedAt = Now });
    }

    private IQueryable<Rider> VisiblePeers(int riderId) =>
        db.Riders.AsNoTracking().Where(x => x.IsActive && x.Id != riderId && !db.BlockedPeers(riderId).Contains(x.Id));

    private IQueryable<CommunityRider> ProjectRiders(IQueryable<Rider> riders, int riderId) =>
        riders.Select(x => new CommunityRider(x.Id, x.DisplayName, x.MotorcycleType, x.Interests,
            db.Follows.Any(f => f.FollowerId == riderId && f.FollowedId == x.Id), db.RiderPhotos.Any(photo => photo.RiderId == x.Id)));

    private async Task RequirePeerAsync(int riderId, int peerId, CancellationToken ct)
    {
        if (!await VisiblePeers(riderId).AnyAsync(x => x.Id == peerId, ct))
            throw ServiceException.Missing("Rider not available.");
    }

    private async Task RequireContentAsync(int riderId, Target target, CancellationToken ct)
    {
        var available = target.RouteId is int routeId
            ? await db.VisibleRoutes(riderId).AnyAsync(x => x.Id == routeId && x.Visibility == RouteVisibility.Public, ct)
            : await db.VisibleRides(riderId).AnyAsync(x => x.Id == target.RideId, ct);
        if (!available) throw ServiceException.Missing("Public content not available.");
    }

    private IQueryable<CommunityReaction> Reactions(Target target) =>
        db.Reactions.Where(x => x.RouteId == target.RouteId && x.RideId == target.RideId);

    private IQueryable<RiderMessage> DirectMessages(int riderId)
    {
        var peers = VisiblePeers(riderId).Select(x => x.Id);
        return db.Messages.Where(x => !x.IsHidden && x.RecipientId != null &&
            (x.SenderId == riderId && peers.Contains(x.RecipientId.Value)
                || x.RecipientId == riderId && peers.Contains(x.SenderId)));
    }

    private async Task<IQueryable<RiderMessage>> ThreadAsync(int riderId, string kind, int id, CancellationToken ct)
    {
        if (kind == "direct")
        {
            await RequirePeerAsync(riderId, id, ct);
            return DirectMessages(riderId).Where(x => x.RecipientId == id || x.SenderId == id);
        }
        if (kind != "ride") throw ServiceException.Invalid("Unknown conversation type.");

        var membership = db.VisibleRides(riderId).Where(x => x.Id == id && (x.OrganizerId == riderId
            || x.Participants.Any(p => p.RiderId == riderId && p.Status == ParticipationStatus.Accepted)));
        if (!await membership.AnyAsync(ct)) throw ServiceException.Missing("Ride chat not available.");

        var blocked = db.BlockedPeers(riderId);
        return db.Messages.Where(x => x.RideId == id && !x.IsHidden && x.Sender.IsActive
            && !blocked.Contains(x.SenderId) && membership.Any());
    }

    private static IQueryable<FeedEntry> RouteEntries(IQueryable<MotorcycleRoute> routes) =>
        routes.OrderByDescending(x => x.PublishedAt ?? x.CreatedAt).ThenByDescending(x => x.Id).Take(20)
            .Select(x => new FeedEntry("route", x.Id, x.Name, x.AuthorId, x.Author.DisplayName, x.PublishedAt ?? x.CreatedAt));

    private static IQueryable<FeedEntry> RideEntries(IQueryable<GroupRide> rides, bool upcoming) =>
        (upcoming ? rides.OrderBy(x => x.StartsAt) : rides.OrderByDescending(x => x.CreatedAt))
            .ThenByDescending(x => x.Id).Take(20)
            .Select(x => new FeedEntry("ride", x.Id, x.Title, x.OrganizerId, x.Organizer.DisplayName, x.CreatedAt));

    private async Task WriteAsync(Func<Task> action, CancellationToken ct)
    {
        try
        {
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
            {
                db.ChangeTracker.Clear();
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
                await action();
                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
            }, ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw ServiceException.Conflict("This record changed. Reload and try again.");
        }
    }

    private record Target(int? RouteId, int? RideId)
    {
        public static Target Parse(string kind, int id) => kind switch
        {
            "route" => new(id, null),
            "ride" => new(null, id),
            _ => throw ServiceException.Invalid("Unknown content type.")
        };
    }
}
