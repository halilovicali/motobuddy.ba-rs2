using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Services.Services;

namespace Motobuddy.WebAPI.Controllers;

[Authorize(Roles = nameof(UserRole.Administrator))]
[Route("api/admin")]
public sealed class AdministrationController(AdminService admin, SupportService support, AnalyticsExport analyticsExport) : RiderControllerBase
{
    [HttpGet("riders")]
    public async Task<IActionResult> Riders([FromQuery] AdminFilter filter, CancellationToken ct) =>
        Ok(await admin.RidersAsync(filter, ct));

    [HttpGet("history/{kind}/{id:int}")]
    public async Task<IActionResult> History(string kind, int id, [FromQuery] PageQuery page, CancellationToken ct) =>
        Ok(await admin.HistoryAsync(kind, id, page, ct));

    [HttpPut("riders/{id:int}")]
    public async Task<IActionResult> Account(int id, AccountAction request, CancellationToken ct)
    {
        await admin.AccountAsync(RiderId, id, request, ct);
        return NoContent();
    }

    [HttpGet("content/{kind}")]
    public async Task<IActionResult> Content(string kind, [FromQuery] AdminFilter filter, CancellationToken ct) =>
        Ok(await admin.ContentAsync(kind, filter, ct));

    [HttpPut("content/{kind}/{id:int}")]
    public async Task<IActionResult> Moderate(string kind, int id, ModerationAction request, CancellationToken ct)
    {
        await admin.ModerateAsync(RiderId, kind, id, request, ct);
        return NoContent();
    }

    [HttpGet("reports")]
    public async Task<IActionResult> Reports([FromQuery] AdminFilter filter, CancellationToken ct) =>
        Ok(await admin.ReportsAsync(filter, ct));

    [HttpGet("reports/{id:int}")]
    public async Task<IActionResult> Report(int id, CancellationToken ct) => Ok(await admin.ReportAsync(id, ct));

    [HttpPut("reports/{id:int}")]
    public async Task<IActionResult> Decide(int id, ReportDecision request, CancellationToken ct)
    {
        await admin.DecideAsync(RiderId, id, request, ct);
        return NoContent();
    }

    [HttpGet("settings")]
    public async Task<IActionResult> Settings([FromQuery] SearchPage page, CancellationToken ct) => Ok(await admin.SettingsAsync(page, ct));

    [HttpPut("settings/{key}")]
    public async Task<IActionResult> Setting(string key, UpdateSetting request, CancellationToken ct)
    {
        await admin.SettingAsync(RiderId, key, request, ct);
        return NoContent();
    }

    [HttpGet("analytics")]
    public async Task<IActionResult> Analytics([FromQuery] AdminFilter filter, CancellationToken ct) =>
        Ok(await admin.AnalyticsAsync(filter, ct));

    [HttpGet("analytics/export")]
    public async Task<IActionResult> Export([FromQuery] AdminFilter filter, CancellationToken ct) =>
        File(await analyticsExport.CsvAsync(filter, ct), "text/csv; charset=utf-8", "motobuddy-analytics.csv");

    [HttpGet("analytics/pdf/{kind}")]
    public async Task<IActionResult> ExportPdf(string kind, [FromQuery] AdminFilter filter, CancellationToken ct) =>
        File(await analyticsExport.PdfAsync(kind, filter, ct), "application/pdf", $"motobuddy-{kind}.pdf");

    [HttpGet("support")]
    public async Task<IActionResult> Tickets([FromQuery] AdminFilter filter, CancellationToken ct) =>
        Ok(await support.TicketsAsync(null, filter, ct));

    [HttpGet("support/{id:int}")]
    public async Task<IActionResult> Ticket(int id, [FromQuery] PageQuery page, CancellationToken ct) =>
        Ok(await support.TicketAsync(id, null, page, ct));

    [HttpPut("support/{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateTicket request, CancellationToken ct)
    {
        await support.UpdateAsync(RiderId, id, request, ct);
        return NoContent();
    }

    [HttpGet("announcements")]
    public async Task<IActionResult> Announcements([FromQuery] SearchPage page, CancellationToken ct) => Ok(await support.AnnouncementsAsync(null, null, page, ct));

    [HttpPost("announcements/preview")]
    public IActionResult Preview(PublishAnnouncement request) => Ok(support.Preview(request));

    [HttpPost("announcements")]
    [Consumes("application/json")]
    public async Task<IActionResult> Publish(PublishAnnouncement request, CancellationToken ct) =>
        StatusCode(201, await support.PublishAsync(request, null, ct));

    [HttpPost("announcements/with-image")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImageService.FileLimit + 32 * 1024)]
    public async Task<IActionResult> PublishWithImage([FromForm] AnnouncementForm request, CancellationToken ct)
    {
        await using var stream = request.Photo.OpenReadStream();
        var jpeg = await ImageService.NormalizeAsync(stream, request.Photo.ContentType, 1024, ct);
        return StatusCode(201, await support.PublishAsync(request.ToRequest(), jpeg, ct));
    }

    [HttpGet("announcements/{id:int}/image")]
    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> AnnouncementImage(int id, CancellationToken ct) =>
        File(await support.AnnouncementImageAsync(id, null, null, ct), "image/jpeg");
}
