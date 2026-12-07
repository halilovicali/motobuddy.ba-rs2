using Motobuddy.Model;

namespace Motobuddy.Services.Database;

public sealed class SavedSearch
{
    public int Id { get; set; }
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
    public string Kind { get; set; } = "";
    public string Label { get; set; } = "";
    public string? Name { get; set; }
    public string? Region { get; set; }
    public int? StyleId { get; set; }
    public int? SurfaceId { get; set; }
    public int? DifficultyId { get; set; }
    public double? MinKm { get; set; }
    public double? MaxKm { get; set; }
    public double? MinRating { get; set; }
    public RidePace? Pace { get; set; }
    public bool HasSpace { get; set; }
}

public sealed class RiderPreferences
{
    public int RiderId { get; set; }
    public bool RideRegistration { get; set; } = true;
    public bool RideChanges { get; set; } = true;
    public bool Messages { get; set; } = true;
    public bool SavedSearches { get; set; } = true;
    public bool Announcements { get; set; } = true;
}

public sealed class FeatureNotice
{
    public int Id { get; set; }
    public int RiderId { get; set; }
    public int? RouteId { get; set; }
    public MotorcycleRoute? Route { get; set; }
    public int? RideId { get; set; }
    public GroupRide? Ride { get; set; }
    public int? PeerId { get; set; }
    public string Kind { get; set; } = "";
    public string Text { get; set; } = "";
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class RoadAlert
{
    public int Id { get; set; }
    public int RouteId { get; set; }
    public MotorcycleRoute Route { get; set; } = null!;
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
    public string Kind { get; set; } = "";
    public string Text { get; set; } = "";
    public bool IsHidden { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class VerifiedReview
{
    public int RideId { get; set; }
    public GroupRide Ride { get; set; } = null!;
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
    public int Stars { get; set; }
    public string? Review { get; set; }
    public DateTime CreatedAt { get; set; }
}
