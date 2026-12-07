namespace Motobuddy.Services.Database;

public sealed class RiderFollow
{
    public int FollowerId { get; set; }
    public Rider Follower { get; set; } = null!;
    public int FollowedId { get; set; }
    public Rider Followed { get; set; } = null!;
}

public sealed class RiderBlock
{
    public int BlockerId { get; set; }
    public Rider Blocker { get; set; } = null!;
    public int BlockedId { get; set; }
    public Rider Blocked { get; set; } = null!;
}

public sealed class CommunityComment
{
    public int Id { get; set; }
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
    public int? RouteId { get; set; }
    public MotorcycleRoute? Route { get; set; }
    public int? RideId { get; set; }
    public GroupRide? Ride { get; set; }
    public required string Text { get; set; }
    public bool IsHidden { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class CommunityReaction
{
    public int Id { get; set; }
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
    public int? RouteId { get; set; }
    public MotorcycleRoute? Route { get; set; }
    public int? RideId { get; set; }
    public GroupRide? Ride { get; set; }
}

public sealed class RiderMessage
{
    public int Id { get; set; }
    public int SenderId { get; set; }
    public Rider Sender { get; set; } = null!;
    public int? RecipientId { get; set; }
    public Rider? Recipient { get; set; }
    public int? RideId { get; set; }
    public GroupRide? Ride { get; set; }
    public required string Text { get; set; }
    public bool IsHidden { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class MessageReport
{
    public int MessageId { get; set; }
    public RiderMessage Message { get; set; } = null!;
    public int ReporterId { get; set; }
    public Rider Reporter { get; set; } = null!;
    public required string Reason { get; set; }
    public DateTime CreatedAt { get; set; }
}
