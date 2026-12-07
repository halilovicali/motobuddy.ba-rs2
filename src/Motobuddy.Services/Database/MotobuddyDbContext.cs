using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Motobuddy.Model;

namespace Motobuddy.Services.Database;

public sealed class MotobuddyDbContext(DbContextOptions<MotobuddyDbContext> options) : DbContext(options)
{
    public DbSet<Rider> Riders => Set<Rider>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<MotorcycleRoute> Routes => Set<MotorcycleRoute>();
    public DbSet<RouteRating> Ratings => Set<RouteRating>();
    public DbSet<RouteFavorite> Favorites => Set<RouteFavorite>();
    public DbSet<GroupRide> Rides => Set<GroupRide>();
    public DbSet<Participation> Participations => Set<Participation>();
    public DbSet<RiderNotification> Notifications => Set<RiderNotification>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        var rider = model.Entity<Rider>();
        rider.Property(x => x.Email).HasMaxLength(254);
        rider.Property(x => x.NormalizedEmail).HasMaxLength(254);
        rider.HasIndex(x => x.NormalizedEmail).IsUnique();
        rider.Property(x => x.DisplayName).HasMaxLength(80);
        rider.Property(x => x.MotorcycleType).HasMaxLength(80);
        rider.Property(x => x.Interests).HasMaxLength(500);

        var category = model.Entity<Category>();
        category.Property(x => x.Name).HasMaxLength(60);
        category.Property(x => x.NormalizedName).HasMaxLength(60);
        category.HasIndex(x => new { x.Kind, x.NormalizedName }).IsUnique().HasFilter("[IsActive] = 1");
        category.HasData(
            new { Id = 1, Kind = CategoryKind.RidingStyle, Name = "Touring", NormalizedName = "TOURING", IsActive = true },
            new { Id = 2, Kind = CategoryKind.RidingStyle, Name = "Adventure", NormalizedName = "ADVENTURE", IsActive = true },
            new { Id = 3, Kind = CategoryKind.Surface, Name = "Asfalt", NormalizedName = "ASFALT", IsActive = true },
            new { Id = 4, Kind = CategoryKind.Surface, Name = "Makadam", NormalizedName = "MAKADAM", IsActive = true },
            new { Id = 5, Kind = CategoryKind.Difficulty, Name = "Lagana", NormalizedName = "LAGANA", IsActive = true },
            new { Id = 6, Kind = CategoryKind.Difficulty, Name = "Srednja", NormalizedName = "SREDNJA", IsActive = true },
            new { Id = 7, Kind = CategoryKind.Difficulty, Name = "Zahtjevna", NormalizedName = "ZAHTJEVNA", IsActive = true });

        var route = model.Entity<MotorcycleRoute>();
        route.Property(x => x.Name).HasMaxLength(100);
        route.Property(x => x.Region).HasMaxLength(80);
        route.Property(x => x.Description).HasMaxLength(2000);
        route.Property(x => x.Version).IsConcurrencyToken();
        route.HasIndex(x => new { x.Visibility, x.IsHidden, x.CreatedAt });

        var rating = model.Entity<RouteRating>();
        rating.HasKey(x => new { x.RouteId, x.RiderId });
        rating.Property(x => x.Review).HasMaxLength(1000);
        model.Entity<RouteFavorite>().HasKey(x => new { x.RouteId, x.RiderId });

        var ride = model.Entity<GroupRide>();
        ride.Property(x => x.Title).HasMaxLength(100);
        ride.Property(x => x.MeetingPlace).HasMaxLength(200);
        ride.Property(x => x.Version).IsConcurrencyToken();
        ride.HasIndex(x => new { x.Status, x.StartsAt });

        model.Entity<Participation>().HasKey(x => new { x.RideId, x.RiderId });

        var notification = model.Entity<RiderNotification>();
        notification.Property(x => x.Type).HasMaxLength(40);
        notification.HasIndex(x => new { x.RiderId, x.CreatedAt });

        foreach (var foreignKey in model.Model.GetEntityTypes().SelectMany(x => x.GetForeignKeys()))
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
    }
}

public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
