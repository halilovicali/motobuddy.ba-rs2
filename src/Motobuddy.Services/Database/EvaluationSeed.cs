using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Services;

namespace Motobuddy.Services.Database;

public sealed class EvaluationSeed(
    MotobuddyDbContext db, IPasswordHasher<Rider> passwords, TimeProvider clock)
{
    public static string Email(string username) => $"{username}@motobuddy.test";

    public async Task RunAsync(CancellationToken ct)
    {
        var desktop = Email("desktop").ToUpperInvariant();
        if (await db.Riders.AnyAsync(x => x.NormalizedEmail == desktop, ct))
            return;

        var now = clock.GetUtcNow().UtcDateTime;
        var administrator = NewRider("desktop", "Demo administrator", UserRole.Administrator, now.AddMonths(-3));
        var mobile = NewRider("mobile", "Demo rider", UserRole.Rider, now.AddMonths(-2));
        var mina = NewRider("mina", "Mina K.", UserRole.Rider, now.AddMonths(-1));
        var emir = NewRider("emir", "Emir D.", UserRole.Rider, now.AddDays(-5));
        var demoRiders = new[] { administrator, mobile, mina, emir };
        db.Riders.AddRange(demoRiders);
        for (var i = 0; i < demoRiders.Length; i++)
            db.RiderPhotos.Add(new RiderPhoto { Rider = demoRiders[i], Jpeg = ImageService.Artwork(220, 220, i) });

        var regions = await db.Categories.Where(x => x.Kind == CategoryKind.Region)
            .ToDictionaryAsync(x => x.Name, x => x.Id, ct);
        var routes = new[]
        {
            NewRoute(mina, "Trebević ascent", regions["Sarajevo"], 1, 3, 6, now.AddDays(-25),
                16500, 1800, [new(43.8563, 18.4131), new(43.8404, 18.4337), new(43.8105, 18.4544)]),
            NewRoute(emir, "Bjelašnica foothills", regions["Sarajevo"], 2, 4, 7, now.AddDays(-15),
                23800, 2870, [new(43.7535, 18.3023), new(43.7316, 18.2774), new(43.7174, 18.2733)]),
            NewRoute(mina, "Neretva valley", regions["Herzegovina"], 1, 3, 5, now.AddDays(-11),
                21300, 2050, [new(43.3471, 17.8078), new(43.3202, 17.8344), new(43.2594, 17.8933)]),
            NewRoute(emir, "Jablanica lakeside", regions["Herzegovina"], 1, 3, 5, now.AddDays(-7),
                14500, 1580, [new(43.6582, 17.7589), new(43.6788, 17.8003), new(43.6936, 17.8311)])
        };
        db.Routes.AddRange(routes);
        db.Ratings.AddRange(
            Rating(mobile, routes[0], 5, now), Rating(mobile, routes[1], 3, now), Rating(mobile, routes[2], 4, now),
            Rating(mina, routes[1], 4, now), Rating(mina, routes[3], 5, now),
            Rating(emir, routes[0], 4, now), Rating(emir, routes[2], 5, now));
        db.Favorites.Add(new RouteFavorite { Rider = mobile, Route = routes[0] });

        var open = new GroupRide
        {
            Organizer = mina, Route = routes[0], Title = "Trebević morning ride", MeetingPlace = "Vijećnica",
            StartsAt = now.AddDays(5), CreatedAt = now.AddDays(-2), Pace = RidePace.Relaxed,
            Capacity = 8, Approval = RideApproval.Open
        };
        var manual = new GroupRide
        {
            Organizer = emir, Route = routes[1], Title = "Bjelašnica gravel ride", MeetingPlace = "Krupa junction",
            StartsAt = now.AddDays(12), CreatedAt = now.AddDays(-1), Pace = RidePace.Moderate,
            Capacity = 6, Approval = RideApproval.Manual
        };
        var finished = new GroupRide
        {
            Organizer = mina, Route = routes[2], Title = "Neretva afternoon ride", MeetingPlace = "Musala square",
            StartsAt = now.AddDays(-4), CreatedAt = now.AddDays(-10), Pace = RidePace.Relaxed,
            Capacity = 8, Approval = RideApproval.Open, Status = RideStatus.Completed
        };
        foreach (var ride in new[] { open, manual, finished })
            ride.EstimatedDurationSeconds = ride.Route.DurationSeconds;
        db.Rides.AddRange(open, manual, finished);
        db.Participations.AddRange(
            new Participation { Rider = mobile, Ride = finished, Status = ParticipationStatus.Accepted,
                Attended = true, UpdatedAt = now.AddDays(-4) },
            new Participation { Rider = mobile, Ride = manual, Status = ParticipationStatus.Pending, UpdatedAt = now });
        db.Notifications.Add(new RiderNotification { Rider = mobile, Ride = finished, Type = "rideAccepted", CreatedAt = now.AddDays(-5) });
        var announcement = new Announcement
        {
            Title = "Welcome to MotoBuddy", Body = "Explore the featured routes and try an upcoming group ride.",
            CreatedAt = now, StartsAt = now
        };
        db.AnnouncementImages.Add(new AnnouncementImage { Announcement = announcement, Jpeg = ImageService.DefaultArtwork });
        var topic = await db.Categories.Where(x => x.Kind == CategoryKind.SupportTopic && x.IsActive)
            .OrderBy(x => x.NormalizedName == "GENERAL" ? 0 : 1).ThenBy(x => x.Id).FirstAsync(ct);
        db.Tickets.Add(new SupportTicket
        {
            Rider = mobile, Title = "Route export question", Description = "How can I load a route on my navigation device?",
            CategoryId = topic.Id, CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
    }

    private Rider NewRider(string username, string name, UserRole role, DateTime created)
    {
        var email = Email(username);
        var rider = new Rider
        {
            Email = email, NormalizedEmail = email.ToUpperInvariant(), DisplayName = name, Role = role, CreatedAt = created
        };
        rider.PasswordHash = passwords.HashPassword(rider, "test");
        return rider;
    }

    private static MotorcycleRoute NewRoute(Rider author, string name, int regionId, int style, int surface,
        int difficulty, DateTime date, double meters, double seconds, RoutePoint[] points) => new()
    {
        Author = author, Name = name, RegionId = regionId, StyleId = style, SurfaceId = surface, DifficultyId = difficulty,
        CreatedAt = date, PublishedAt = date, Visibility = RouteVisibility.Public, DistanceMeters = meters,
        DurationSeconds = seconds, PathJson = JsonSerializer.Serialize(new PlannedPath([points[0], points[^1]], points, meters, seconds))
    };

    private static RouteRating Rating(Rider rider, MotorcycleRoute route, int stars, DateTime date) =>
        new() { Rider = rider, Route = route, Stars = stars, UpdatedAt = date };
}
