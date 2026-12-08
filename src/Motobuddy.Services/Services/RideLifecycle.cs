using Motobuddy.Model;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

internal static class RideLifecycle
{
    internal static bool Cancel(GroupRide ride)
    {
        if (ride.Status == RideStatus.Cancelled) return false;
        if (ride.Status != RideStatus.Scheduled)
            throw ServiceException.Conflict("Only a scheduled ride can be cancelled.");
        ride.Status = RideStatus.Cancelled;
        return true;
    }

    internal static void Complete(GroupRide ride, DateTime now)
    {
        if (ride.Status != RideStatus.Scheduled || ride.StartsAt > now)
            throw ServiceException.Conflict("Only a started, scheduled ride can be completed.");
        ride.Status = RideStatus.Completed;
    }
}
