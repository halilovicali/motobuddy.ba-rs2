using System.ComponentModel.DataAnnotations;
using Motobuddy.Model.Requests;

namespace Motobuddy.WebAPI.Controllers;

public sealed class PhotoForm
{
    [Required] public IFormFile Photo { get; set; } = null!;
}

public sealed class AnnouncementForm
{
    [Required, StringLength(120)] public string Title { get; set; } = "";
    [Required, StringLength(5000)] public string Body { get; set; } = "";
    [Required] public string Audience { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    [Required] public IFormFile Photo { get; set; } = null!;

    public PublishAnnouncement ToRequest() => new(Title, Body, Audience, StartsAt, ExpiresAt);
}
