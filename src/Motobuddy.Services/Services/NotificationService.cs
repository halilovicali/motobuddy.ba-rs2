using Microsoft.EntityFrameworkCore;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class NotificationService(MotobuddyDbContext db)
{
    public Task<PageResult<NotificationResponse>> ListAsync(int riderId, PageQuery page, CancellationToken ct) =>
        db.Notifications.AsNoTracking().Where(x => x.RiderId == riderId
            && db.VisibleRides(riderId).Any(ride => ride.Id == x.RideId)
            && !db.Preferences.Any(p => p.RiderId == riderId
                && (x.Type == "rideUpdated" || x.Type == "rideCancelled" ? !p.RideChanges : !p.RideRegistration)))
            .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Select(x => new NotificationResponse(x.Id, x.Type, x.RideId, x.IsRead, x.CreatedAt))
            .ToPageAsync(page, ct);

    public async Task MarkReadAsync(int notificationId, int riderId, CancellationToken ct)
    {
        var notification = await db.Notifications.SingleOrDefaultAsync(x => x.Id == notificationId && x.RiderId == riderId, ct)
            ?? throw ServiceException.Missing("Notification not found.");
        notification.IsRead = true;
        await db.SaveChangesAsync(ct);
    }
}
