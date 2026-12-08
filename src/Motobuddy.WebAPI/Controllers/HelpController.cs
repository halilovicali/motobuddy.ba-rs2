using Microsoft.AspNetCore.Mvc;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Services.Services;

namespace Motobuddy.WebAPI.Controllers;

[Route("api/help")]
public sealed class HelpController(SupportService support, CommunityService community) : RiderControllerBase
{
    [HttpPost("reports")]
    public async Task<IActionResult> Report(FileReport request, CancellationToken ct)
    {
        await community.FileReportAsync(RiderId, request, ct);
        return NoContent();
    }

    [HttpGet("tickets")]
    public async Task<IActionResult> Tickets([FromQuery] AdminFilter filter, CancellationToken ct) =>
        Ok(await support.TicketsAsync(RiderId, filter, ct));

    [HttpGet("tickets/{id:int}")]
    public async Task<IActionResult> Ticket(int id, [FromQuery] PageQuery page, CancellationToken ct) =>
        Ok(await support.TicketAsync(id, RiderId, page, ct));

    [HttpPost("tickets")]
    public async Task<IActionResult> Open(OpenTicket request, CancellationToken ct) =>
        StatusCode(201, await support.OpenAsync(RiderId, request, ct));

    [HttpGet("notices")]
    public async Task<IActionResult> Notices([FromQuery] PageQuery page, CancellationToken ct) =>
        Ok(await support.NoticesAsync(RiderId, page, ct));

    [HttpGet("announcements")]
    public async Task<IActionResult> Announcements([FromQuery] SearchPage page, CancellationToken ct) =>
        Ok(await support.AnnouncementsAsync(User.IsInRole(nameof(UserRole.Administrator)) ? UserRole.Administrator : UserRole.Rider, RiderId, page, ct));

    [HttpGet("announcements/{id:int}/image")]
    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> AnnouncementImage(int id, CancellationToken ct) => File(
        await support.AnnouncementImageAsync(id,
            User.IsInRole(nameof(UserRole.Administrator)) ? UserRole.Administrator : UserRole.Rider, RiderId, ct),
        "image/jpeg");
}
