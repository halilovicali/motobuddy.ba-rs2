using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class AdminService(MotobuddyDbContext db, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<PageResult<AdminRider>> RidersAsync(AdminFilter filter, CancellationToken ct)
    {
        var now = Now;
        var search = filter.Search?.Trim().ToUpperInvariant();
        var query = db.Riders.AsNoTracking().Where(x =>
            (search == null || x.DisplayName.ToUpper().Contains(search) || x.NormalizedEmail.Contains(search))
            && (filter.Status == null || (x.IsActive || x.SuspendedUntil != null && x.SuspendedUntil <= now
                ? "Active" : x.SuspendedUntil != null ? "Suspended" : "Deactivated") == filter.Status));
        return Dates(query, x => x.CreatedAt, filter).OrderBy(x => x.DisplayName).ThenBy(x => x.Id)
            .Select(x => new AdminRider(x.Id, x.DisplayName, x.Email, x.Role.ToString(),
                x.IsActive || x.SuspendedUntil != null && x.SuspendedUntil <= now ? "Active"
                    : x.SuspendedUntil != null ? "Suspended" : "Deactivated", x.SuspendedUntil, x.CreatedAt,
                x.MotorcycleType, x.Interests, db.RiderPhotos.Any(photo => photo.RiderId == x.Id)))
            .ToPageAsync(filter, ct);
    }

    public Task<PageResult<AdminAuditResponse>> HistoryAsync(string kind, int id, PageQuery page, CancellationToken ct) =>
        db.Audit.AsNoTracking().Where(x => x.Target == kind && x.TargetId == id)
            .OrderByDescending(x => x.Id)
            .Select(x => new AdminAuditResponse(db.Riders.Where(r => r.Id == x.AdministratorId)
                .Select(r => r.DisplayName).FirstOrDefault() ?? "Administrator", x.Action, x.Reason, x.CreatedAt))
            .ToPageAsync(page, ct);

    public Task AccountAsync(int admin, int id, AccountAction request, CancellationToken ct) =>
        TransactionAsync(async () =>
        {
            await ApplyAccountAsync(admin, id, request, ct);
        }, ct);

    private async Task ApplyAccountAsync(int admin, int id, AccountAction request, CancellationToken ct)
    {
        var now = Now;
        var rider = await db.Riders.FindAsync([id], ct) ?? throw ServiceException.Missing("Rider not found.");
        var action = OneOf(request.Action, "Suspend", "Deactivate", "Restore");
        var until = request.Until?.UtcDateTime;
        if (action == "Suspend" && (until == null || until <= now))
            throw ServiceException.Invalid("Choose a future end date.");
        if (action != "Restore" && (rider.Id == admin || rider.Role == UserRole.Administrator &&
            !await db.Riders.AnyAsync(x => x.Id != id && x.Role == UserRole.Administrator &&
                (x.IsActive || x.SuspendedUntil != null && x.SuspendedUntil <= now), ct)))
            throw ServiceException.Conflict("Your own account and the last active administrator are protected.");

        rider.IsActive = action == "Restore";
        rider.SuspendedUntil = action == "Suspend" ? until : null;
        Audit(admin, "rider", id, action, $"{request.Reason.Trim()} — {request.Note.Trim()}");
        Notice(id, $"Account action: {action}. {request.Reason.Trim()}"
            + (action == "Suspend" ? $" Until {until:yyyy-MM-dd HH:mm} UTC." : ""));
    }

    public Task<PageResult<AdminContent>> ContentAsync(string kind, AdminFilter filter, CancellationToken ct)
    {
        var now = Now;
        var reports = db.ContentReports.Where(x => x.Target == kind);
        var categoryName = filter.CategoryName;
        var routes = db.Routes.Where(x => (filter.Region == null || x.RegionCategory.Name == filter.Region)
            && (categoryName == null || "Style: " + x.Style.Name == categoryName
                || "Surface: " + x.Surface.Name == categoryName || "Difficulty: " + x.Difficulty.Name == categoryName)
            && (filter.CategoryId == null || x.StyleId == filter.CategoryId
                || x.SurfaceId == filter.CategoryId || x.DifficultyId == filter.CategoryId));
        var routeIds = routes.Select(x => x.Id);
        var query = kind switch
        {
            "route" => routes.AsNoTracking().Where(x => x.Visibility == RouteVisibility.Public)
                .Select(x => new { x.Id, Name = x.Name, AuthorId = x.AuthorId, Author = x.Author.DisplayName,
                    Status = x.IsRemoved ? "Removed" : x.IsHidden ? "Hidden" : "Public", x.CreatedAt,
                    Reports = reports.Count(r => r.TargetId == x.Id) }),
            "ride" => db.Rides.AsNoTracking().Where(x => routeIds.Contains(x.RouteId)
                && ((filter.Region == null && categoryName == null) || x.Route.Visibility == RouteVisibility.Public))
                .Select(x => new { x.Id, Name = x.Title, AuthorId = x.OrganizerId, Author = x.Organizer.DisplayName,
                    Status = x.IsRemoved ? "Removed" : x.IsHidden ? "Hidden" : x.Status == RideStatus.Cancelled ? "Cancelled"
                        : x.Status == RideStatus.Completed ? "Completed" : x.StartsAt > now ? "Upcoming" : "Started", x.CreatedAt,
                    Reports = reports.Count(r => r.TargetId == x.Id) }),
            _ => throw ServiceException.Invalid("Choose routes or rides.")
        };
        query = query.Where(x => (filter.Search == null || x.Name.Contains(filter.Search) || x.Author.Contains(filter.Search))
            && (filter.Status == null || x.Status == filter.Status) && (filter.AuthorId == null || x.AuthorId == filter.AuthorId)
            && (filter.MinReports == null || x.Reports >= filter.MinReports));
        return Dates(query, x => x.CreatedAt, filter).OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Select(x => new AdminContent(x.Id, x.Name, x.AuthorId, x.Author, x.Status, x.CreatedAt, x.Reports))
            .ToPageAsync(filter, ct);
    }

    public Task ModerateAsync(int admin, string kind, int id, ModerationAction request, CancellationToken ct) =>
        TransactionAsync(() => ApplyModerationAsync(admin, kind, id, request.Action, request.Reason, ct), ct);

    private async Task ApplyModerationAsync(int admin, string kind, int id, string requestedAction, string reason, CancellationToken ct)
    {
        var action = kind == "ride" ? OneOf(requestedAction, "Hide", "Restore", "Remove", "Cancel")
            : OneOf(requestedAction, "Hide", "Restore", "Remove");
        var hidden = action != "Restore";
        var removed = action == "Remove";
        switch (kind)
        {
            case "route":
                var route = await db.Routes.FindAsync([id], ct) ?? throw ServiceException.Missing("Route not found.");
                var now = Now;
                if (removed && await db.Rides.AnyAsync(x => x.RouteId == id && !x.IsRemoved
                    && x.Status == RideStatus.Scheduled && x.StartsAt > now, ct))
                    throw ServiceException.Conflict("Cancel the future ride or change its route before removing this route.");
                if (route.IsRemoved) throw ServiceException.Conflict("This route was permanently removed.");
                route.IsHidden = hidden;
                route.IsRemoved = removed;
                route.Version = Guid.NewGuid();
                break;
            case "ride":
                var ride = await db.Rides.FindAsync([id], ct) ?? throw ServiceException.Missing("Ride not found.");
                if (ride.IsRemoved) throw ServiceException.Conflict("This ride was permanently removed.");
                if (action != "Cancel") ride.IsHidden = hidden;
                ride.IsRemoved = removed;
                ride.Version = Guid.NewGuid();
                if ((action == "Cancel" || removed && ride.Status == RideStatus.Scheduled) && RideLifecycle.Cancel(ride))
                {
                    var riders = await db.Participations.Where(x => x.RideId == id &&
                        (x.Status == ParticipationStatus.Accepted || x.Status == ParticipationStatus.Pending))
                        .Select(x => x.RiderId).ToListAsync(ct);
                    var muted = await db.Preferences.Where(x => riders.Contains(x.RiderId) && !x.RideChanges)
                        .Select(x => x.RiderId).ToListAsync(ct);
                    foreach (var rider in riders.Except(muted))
                        db.FeatureNotices.Add(new FeatureNotice { RiderId = rider, Kind = "rideChange",
                            Text = $"Ride cancelled: {ride.Title}. {reason.Trim()}", CreatedAt = Now });
                }
                break;
            case "comment" when !removed:
                var comment = await db.Comments.FindAsync([id], ct) ?? throw ServiceException.Missing("Comment not found.");
                comment.IsHidden = hidden;
                break;
            case "roadAlert" when !removed:
                var alert = await db.RoadAlerts.FindAsync([id], ct) ?? throw ServiceException.Missing("Road alert not found.");
                alert.IsHidden = hidden;
                break;
            case "message" when !removed:
                var message = await db.Messages.FindAsync([id], ct) ?? throw ServiceException.Missing("Message not found.");
                message.IsHidden = hidden;
                break;
            default:
                throw ServiceException.Invalid("This action is unavailable for that content.");
        }
        Audit(admin, kind, id, action, reason.Trim());
    }

    public Task<PageResult<AdminReportResponse>> ReportsAsync(AdminFilter filter, CancellationToken ct) =>
        Dates(db.ContentReports.AsNoTracking().Where(x => (filter.Status == null || x.Status == filter.Status)
            && (filter.SameTargetAs == null || x.Id != filter.SameTargetAs && db.ContentReports.Any(target =>
                target.Id == filter.SameTargetAs && target.Target == x.Target && target.TargetId == x.TargetId))
            && (filter.Search == null || x.Target.Contains(filter.Search) || x.Reason.Contains(filter.Search))),
            x => x.CreatedAt, filter).OrderByDescending(x => x.Id).Select(ReportSummary).ToPageAsync(filter, ct);

    private static System.Linq.Expressions.Expression<Func<ContentReport, AdminReportResponse>> ReportSummary =>
        x => new(x.Id, x.ReporterId, x.Reporter.DisplayName, x.Target, x.TargetId, x.Reason,
            x.Description, x.Status, x.MergedIntoId, x.CreatedAt);

    public async Task<ReportDetail> ReportAsync(int id, CancellationToken ct)
    {
        var report = await db.ContentReports.AsNoTracking().Where(x => x.Id == id).Select(ReportSummary).SingleOrDefaultAsync(ct)
            ?? throw ServiceException.Missing("Report not found.");
        var targetId = report.TargetId;
        AdminReportTarget? content = report.Target switch
        {
            "rider" => await db.Riders.Where(x => x.Id == targetId)
                .Select(x => new AdminReportTarget(x.DisplayName, x.Interests)).SingleOrDefaultAsync(ct),
            "route" => await db.Routes.Where(x => x.Id == targetId && x.Visibility == RouteVisibility.Public)
                .Select(x => new AdminReportTarget(x.Name, x.Description)).SingleOrDefaultAsync(ct),
            "ride" => await db.Rides.Where(x => x.Id == targetId)
                .Select(x => new AdminReportTarget(x.Title, x.MeetingPlace)).SingleOrDefaultAsync(ct),
            "comment" => await db.Comments.Where(x => x.Id == targetId &&
                    (x.RideId != null || x.Route!.Visibility == RouteVisibility.Public))
                .Select(x => new AdminReportTarget("Reported comment", x.Text)).SingleOrDefaultAsync(ct),
            "roadAlert" => await db.RoadAlerts.Where(x => x.Id == targetId && x.Route.Visibility == RouteVisibility.Public)
                .Select(x => new AdminReportTarget(x.Kind, x.Text)).SingleOrDefaultAsync(ct),
            "message" => await db.Messages.Where(x => x.Id == targetId)
                .Select(x => new AdminReportTarget("Reported message", x.Text)).SingleOrDefaultAsync(ct),
            _ => null
        };
        return new(report, content);
    }

    public Task DecideAsync(int admin, int id, ReportDecision request, CancellationToken ct) =>
        TransactionAsync(async () =>
        {
            var report = await db.ContentReports.FindAsync([id], ct) ?? throw ServiceException.Missing("Report not found.");
            if (report.Status != "Open") throw ServiceException.Conflict("This report is already closed.");
            var action = OneOf(request.Action, "Close", "Hide", "Restore", "Remove", "Suspend", "Merge");
            if (action == "Merge")
            {
                var target = await db.ContentReports.SingleOrDefaultAsync(x => x.Id == request.MergeIntoId
                    && x.Id != id && x.Status == "Open" && x.Target == report.Target && x.TargetId == report.TargetId, ct)
                    ?? throw ServiceException.Invalid("Select another open report about the same content.");
                report.Status = "Merged";
                report.MergedIntoId = target.Id;
            }
            else
            {
                if (action == "Suspend")
                {
                    if (report.Target != "rider") throw ServiceException.Invalid("Suspension requires a profile report.");
                    await ApplyAccountAsync(admin, report.TargetId,
                        new AccountAction("Suspend", request.Reason, $"Report #{id}", request.Until), ct);
                }
                else if (action != "Close")
                    await ApplyModerationAsync(admin, report.Target, report.TargetId, action, request.Reason, ct);
                report.Status = "Closed";
            }
            Audit(admin, "report", id, action, request.Reason.Trim());
        }, ct);

    public Task<PageResult<SettingResponse>> SettingsAsync(SearchPage page, CancellationToken ct) =>
        db.Settings.AsNoTracking().Where(x => page.Search == null || x.Key.Contains(page.Search)).OrderBy(x => x.Key)
            .Select(x => new SettingResponse(x.Key, x.Value)).ToPageAsync(page, ct);

    public Task SettingAsync(int admin, string key, UpdateSetting request, CancellationToken ct) =>
        TransactionAsync(async () =>
        {
            if (key.Length > 80 || !key.All(x => char.IsAsciiLetterOrDigit(x) || x is '-' or '_'))
                throw ServiceException.Invalid("Use letters, numbers, hyphens, or underscores in the setting key.");
            var setting = await db.Settings.FindAsync([key], ct);
            if (setting is null)
            {
                setting = new PlatformSetting { Key = key };
                db.Settings.Add(setting);
            }
            setting.Value = request.Value.Trim();
            Audit(admin, "setting", 0, "Update", key);
        }, ct);

    public async Task<AnalyticsSummary> AnalyticsAsync(AdminFilter filter, CancellationToken ct)
    {
        var now = Now;
        var routes = Dates(db.Routes.Where(x => x.Visibility == RouteVisibility.Public && !x.IsHidden), x => x.CreatedAt, filter);
        var rides = Dates(db.Rides.Where(x => !x.IsHidden && !x.Route.IsHidden), x => x.CreatedAt, filter);
        var riders = Dates(db.Riders.AsQueryable(), x => x.CreatedAt, filter);
        var ratings = Dates(db.Ratings.Where(x => x.Route.Visibility == RouteVisibility.Public && !x.Route.IsHidden), x => x.UpdatedAt, filter);
        var openReports = Dates(db.ContentReports.Where(x => x.Status == "Open"), x => x.CreatedAt, filter);
        var openTickets = Dates(db.Tickets.Where(x => x.Status != "Resolved"), x => x.CreatedAt, filter);
        var metrics = new Metric[]
        {
            new("Registered users", await riders.CountAsync(ct), "Users"),
            new("Active accounts", await riders.CountAsync(x => x.IsActive || x.SuspendedUntil != null && x.SuspendedUntil <= now, ct), "Users"),
            new("Suspended accounts", await riders.CountAsync(x => !x.IsActive && x.SuspendedUntil > now, ct), "Users"),
            new("Public routes", await routes.CountAsync(ct), "Routes"),
            new("Rides created", await rides.CountAsync(ct), "Rides"),
            new("Upcoming rides", await rides.CountAsync(x => x.Status == RideStatus.Scheduled && x.StartsAt > now, ct), "Rides"),
            new("Ride registrations", await Dates(db.Participations.Where(x => !x.Ride.IsHidden && !x.Ride.Route.IsHidden),
                x => x.UpdatedAt, filter).CountAsync(ct), "Rides"),
            new("Average route rating", await ratings.AverageAsync(x => (double?)x.Stars, ct) ?? 0, "Routes"),
            new("Open reports", await openReports.CountAsync(ct), "Reports"),
            new("Unresolved tickets", await openTickets.CountAsync(ct), "Support")
        };
        var regions = await routes.GroupBy(x => x.RegionCategory.Name).OrderBy(x => x.Key)
            .Select(x => new Metric("Routes — " + x.Key, x.Count(), "Routes", "region", x.Key)).ToListAsync(ct);
        regions.AddRange(await rides.Where(x => x.Route.Visibility == RouteVisibility.Public)
            .GroupBy(x => x.Route.RegionCategory.Name).OrderBy(x => x.Key)
            .Select(x => new Metric("Rides — " + x.Key, x.Count(), "Rides", "region", x.Key)).ToListAsync(ct));
        var userGrowth = await riders.GroupBy(x => new { x.CreatedAt.Year, x.CreatedAt.Month })
            .OrderBy(x => x.Key.Year).ThenBy(x => x.Key.Month)
            .Select(x => new { x.Key.Year, x.Key.Month, Count = x.Count() }).ToListAsync(ct);
        var ridesWithPublicRoutes = rides.Where(x => x.Route.Visibility == RouteVisibility.Public);
        var categories = new List<Metric>();
        foreach (var (dimension, routeNames, rideNames) in new[]
        {
            ("Style", routes.Select(x => x.Style.Name), ridesWithPublicRoutes.Select(x => x.Route.Style.Name)),
            ("Surface", routes.Select(x => x.Surface.Name), ridesWithPublicRoutes.Select(x => x.Route.Surface.Name)),
            ("Difficulty", routes.Select(x => x.Difficulty.Name), ridesWithPublicRoutes.Select(x => x.Route.Difficulty.Name))
        })
        {
            categories.AddRange(await CategoryCountsAsync(routeNames, "Routes", dimension, ct));
            categories.AddRange(await CategoryCountsAsync(rideNames, "Rides", dimension, ct));
        }
        return new(metrics, regions, categories, userGrowth.Select(x =>
            new Metric($"{x.Year:D4}-{x.Month:D2}", x.Count, "Users")).ToList());
    }

    private static Task<List<Metric>> CategoryCountsAsync(
        IQueryable<string> names, string section, string dimension, CancellationToken ct) =>
        names.GroupBy(x => x).OrderBy(x => x.Key).Select(x => new Metric(
            section + " — " + dimension + ": " + x.Key, x.Count(), section, "categoryName",
            dimension + ": " + x.Key)).ToListAsync(ct);

    public static IQueryable<T> Dates<T>(IQueryable<T> data, System.Linq.Expressions.Expression<Func<T, DateTime>> selector, AdminFilter filter)
    {
        var value = selector.Body;
        var from = filter.From?.UtcDateTime;
        var to = filter.To?.UtcDateTime;
        if (from > to) throw ServiceException.Invalid("The end date must follow the start date.");
        if (from is DateTime start) data = data.Where(System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(
            System.Linq.Expressions.Expression.GreaterThanOrEqual(value, System.Linq.Expressions.Expression.Constant(start)), selector.Parameters));
        if (to is DateTime end) data = data.Where(System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(
            System.Linq.Expressions.Expression.LessThanOrEqual(value, System.Linq.Expressions.Expression.Constant(end)), selector.Parameters));
        return data;
    }

    internal static string OneOf(string value, params string[] valid) =>
        valid.Contains(value) ? value : throw ServiceException.Invalid("Choose a valid value.");

    internal void Audit(int admin, string target, int id, string action, string reason) =>
        db.Audit.Add(new AdminAudit { AdministratorId = admin, Target = target, TargetId = id, Action = action,
            Reason = reason, CreatedAt = Now });

    internal void Notice(int rider, string text, int? ticket = null) =>
        db.AccountNotices.Add(new AccountNotice { RiderId = rider, Text = text, TicketId = ticket, CreatedAt = Now });

    internal Task TransactionAsync(Func<Task> action, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            await action();
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }, ct);
}
