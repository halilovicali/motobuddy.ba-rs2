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
            .Select(x => new NotificationResponse(x.Id, x.Type, x.RideId, x.IsRead, x.CreatedAt,
                Title(x.Type), x.Detail == null ? x.Ride.Title : x.Ride.Title + " · " + x.Detail))
            .ToPageAsync(page, ct);

    public async Task MarkReadAsync(int notificationId, int riderId, CancellationToken ct)
    {
        var notification = await db.Notifications.SingleOrDefaultAsync(x => x.Id == notificationId && x.RiderId == riderId, ct)
            ?? throw ServiceException.Missing("Notification not found.");
        notification.IsRead = true;
        await db.SaveChangesAsync(ct);
    }

    private static string Title(string type) => type switch
    {
        "rideUpdated" => "A ride was updated",
        "rideCancelled" => "A ride was cancelled",
        "rideRequested" => "A rider requested a spot",
        "rideJoined" => "A rider joined your ride",
        "rideWithdrawn" => "A rider withdrew",
        "rideAccepted" => "Your ride request was accepted",
        "rideDeclined" => "Your ride request was declined",
        "rideRemoved" => "You were removed from a ride",
        _ => "Ride notification"
    };
}
