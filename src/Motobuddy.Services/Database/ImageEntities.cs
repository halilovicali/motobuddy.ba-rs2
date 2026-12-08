namespace Motobuddy.Services.Database;

public sealed class RiderPhoto
{
    public int RiderId { get; set; }
    public Rider Rider { get; set; } = null!;
    public required byte[] Jpeg { get; set; }
}

public sealed class AnnouncementImage
{
    public int AnnouncementId { get; set; }
    public Announcement Announcement { get; set; } = null!;
    public required byte[] Jpeg { get; set; }
}
