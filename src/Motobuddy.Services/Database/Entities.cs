using Motobuddy.Model;

namespace Motobuddy.Services.Database;

public sealed class Rider
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public required string NormalizedEmail { get; set; }
    public required string DisplayName { get; set; }
    public string PasswordHash { get; set; } = "";
    public Guid CredentialStamp { get; set; }
    public string? MotorcycleType { get; set; }
    public string? Interests { get; set; }
    public UserRole Role { get; set; } = UserRole.Rider;
    public bool IsActive { get; set; } = true;
    public DateTime? SuspendedUntil { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class RevokedSession
{
    public Guid Id { get; set; }
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
    public DateTime ExpiresAt { get; set; }
}

public sealed class PasswordRecovery
{
    public required string Id { get; set; }
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
    public Guid CredentialStamp { get; set; }
    public DateTime ExpiresAt { get; set; }
}

public sealed class Category
{
    public int Id { get; set; }
    public CategoryKind Kind { get; set; }
    public required string Name { get; set; }
    public required string NormalizedName { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class MotorcycleRoute
{
    public int Id { get; set; }
    public int? SourceRouteId { get; set; }
    public MotorcycleRoute? SourceRoute { get; set; }
    public DateTime? PublishedAt { get; set; }
    public int AuthorId { get; set; }
    public Rider Author { get; set; } = null!;
    public required string Name { get; set; }
    public int RegionId { get; set; }
    public Category RegionCategory { get; set; } = null!;
    public string? Description { get; set; }
    public int StyleId { get; set; }
    public Category Style { get; set; } = null!;
    public int SurfaceId { get; set; }
    public Category Surface { get; set; } = null!;
    public int DifficultyId { get; set; }
    public Category Difficulty { get; set; } = null!;
    public RouteVisibility Visibility { get; set; }
    public bool IsHidden { get; set; }
    public bool IsRemoved { get; set; }
    public required string PathJson { get; set; }
    public double DistanceMeters { get; set; }
    public double DurationSeconds { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public ICollection<RouteRating> Ratings { get; } = new List<RouteRating>();
    public ICollection<RouteFavorite> Favorites { get; } = new List<RouteFavorite>();
}

public sealed class RouteRating
{
    public int RouteId { get; set; }
    public MotorcycleRoute Route { get; set; } = null!;
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
    public int Stars { get; set; }
    public string? Review { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class RouteFavorite
{
    public int RouteId { get; set; }
    public MotorcycleRoute Route { get; set; } = null!;
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
}

public sealed class GroupRide
{
    public int Id { get; set; }
    public int RouteId { get; set; }
    public MotorcycleRoute Route { get; set; } = null!;
    public int OrganizerId { get; set; }
    public Rider Organizer { get; set; } = null!;
    public required string Title { get; set; }
    public DateTime StartsAt { get; set; }
    public required string MeetingPlace { get; set; }
    public double EstimatedDurationSeconds { get; set; }
    public RidePace Pace { get; set; }
    public int Capacity { get; set; }
    public RideApproval Approval { get; set; }
    public bool IsHidden { get; set; }
    public bool IsRemoved { get; set; }
    public RideStatus Status { get; set; } = RideStatus.Scheduled;
    public DateTime CreatedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public ICollection<Participation> Participants { get; } = new List<Participation>();
}

public sealed class Participation
{
    public int RideId { get; set; }
    public GroupRide Ride { get; set; } = null!;
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
    public ParticipationStatus Status { get; set; }
    public string? DecisionReason { get; set; }
    public bool Attended { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class ParticipationEvent
{
    public int Id { get; set; }
    public int RideId { get; set; }
    public int RiderId { get; set; }
    public Participation Registration { get; set; } = null!;
    public int ActorId { get; set; }
    public Rider Actor { get; set; } = null!;
    public ParticipationStatus Status { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class RiderNotification
{
    public int Id { get; set; }
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
    public int RideId { get; set; }
    public GroupRide Ride { get; set; } = null!;
    public required string Type { get; set; }
    public string? Detail { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}
