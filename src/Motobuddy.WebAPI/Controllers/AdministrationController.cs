using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Services.Services;

namespace Motobuddy.WebAPI.Controllers;

[Authorize(Roles = nameof(UserRole.Administrator))]
[Route("api/admin")]
public sealed class AdministrationController(AdminService admin, SupportService support) : RiderControllerBase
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
    public async Task<IActionResult> Settings(CancellationToken ct) => Ok(await admin.SettingsAsync(ct));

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
    public async Task<IActionResult> Export([FromQuery] AdminFilter filter, CancellationToken ct)
    {
        var report = await admin.AnalyticsAsync(filter, ct);
        var csv = new StringBuilder("Section,Metric,Value\r\n");
        foreach (var (section, entries) in new[] { ("Totals", report.Metrics), ("Regions", report.Regions),
            ("Categories", report.Categories), ("User growth", report.UserGrowth) })
        {
            foreach (var metric in entries)
                csv.Append(section).Append(',').Append(EscapeCell(metric.Name)).Append(',')
                    .Append(metric.Value.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        }
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv; charset=utf-8", "motobuddy-analytics.csv");
    }

    private static string EscapeCell(string value)
    {
        var text = value.TrimStart();
        if (text.Length != 0 && text[0] is '=' or '+' or '-' or '@')
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    [HttpGet("support")]
    public async Task<IActionResult> Tickets([FromQuery] AdminFilter filter, CancellationToken ct) =>
        Ok(await support.TicketsAsync(null, filter, ct));

    [HttpGet("support/{id:int}")]
    public async Task<IActionResult> Ticket(int id, CancellationToken ct) => Ok(await support.TicketAsync(id, null, ct));

    [HttpPut("support/{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateTicket request, CancellationToken ct)
    {
        await support.UpdateAsync(RiderId, id, request, ct);
        return NoContent();
    }

    [HttpGet("announcements")]
    public async Task<IActionResult> Announcements(CancellationToken ct) => Ok(await support.AnnouncementsAsync(null, null, ct));

    [HttpPost("announcements/preview")]
    public IActionResult Preview(PublishAnnouncement request) => Ok(support.Preview(request));

    [HttpPost("announcements")]
    public async Task<IActionResult> Publish(PublishAnnouncement request, CancellationToken ct) =>
        StatusCode(201, await support.PublishAsync(RiderId, request, ct));
}
