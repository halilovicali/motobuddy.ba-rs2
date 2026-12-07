using Motobuddy.Model;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

internal static class CommunityVisibility
{
    public static IQueryable<int> BlockedPeers(this MotobuddyDbContext db, int riderId) =>
        db.Blocks.Where(x => x.BlockerId == riderId || x.BlockedId == riderId)
            .Select(x => x.BlockerId == riderId ? x.BlockedId : x.BlockerId);

    public static IQueryable<MotorcycleRoute> VisibleRoutes(this MotobuddyDbContext db, int riderId)
    {
        var blocked = db.BlockedPeers(riderId);
        return db.Routes.VisibleTo(riderId).Where(x => x.Author.IsActive && !blocked.Contains(x.AuthorId));
    }

    public static IQueryable<GroupRide> VisibleRides(this MotobuddyDbContext db, int riderId)
    {
        var blocked = db.BlockedPeers(riderId);
        return db.Rides.Where(x => !x.IsHidden && !x.Route.IsHidden && x.Route.Author.IsActive && x.Organizer.IsActive
            && !blocked.Contains(x.OrganizerId) && !blocked.Contains(x.Route.AuthorId));
    }
}
