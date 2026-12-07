using Microsoft.AspNetCore.Mvc;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;
using Motobuddy.Services.Services;

namespace Motobuddy.WebAPI.Controllers;

[Route("api/rider-tools")]
public sealed class RiderToolsController(RiderToolsService tools) : RiderControllerBase
{
    [HttpGet("searches")]
    public Task<IReadOnlyList<SavedSearch>> Searches(CancellationToken ct) => tools.SearchesAsync(RiderId, ct);
    [HttpPost("searches")]
    public async Task<IActionResult> SaveSearch(SavedSearchRequest request, CancellationToken ct) =>
        StatusCode(201, await tools.SaveSearchAsync(RiderId, request, ct));
    [HttpDelete("searches/{id:int}")]
    public async Task<IActionResult> DeleteSearch(int id, CancellationToken ct)
    {
        await tools.DeleteSearchAsync(RiderId, id, ct);
        return NoContent();
    }

    [HttpGet("preferences")]
    public Task<RiderPreferences> Preferences(CancellationToken ct) => tools.PreferencesAsync(RiderId, ct);
    [HttpPut("preferences")]
    public Task<RiderPreferences> Preferences(PreferencesRequest request, CancellationToken ct) =>
        tools.UpdatePreferencesAsync(RiderId, request, ct);

    [HttpGet("notices")]
    public Task<PageResult<FeatureNotice>> Notices([FromQuery] PageQuery page, CancellationToken ct) =>
        tools.NoticesAsync(RiderId, page, ct);
    [HttpPut("notices/{id:int}/read")]
    public async Task<IActionResult> Read(int id, CancellationToken ct)
    {
        await tools.MarkReadAsync(RiderId, id, ct);
        return NoContent();
    }

    [HttpGet("routes/{id:int}/alerts")]
    public Task<IReadOnlyList<RoadAlertResponse>> Alerts(int id, CancellationToken ct) => tools.AlertsAsync(id, RiderId, ct);
    [HttpPost("routes/{id:int}/alerts")]
    public async Task<IActionResult> Alert(int id, RoadAlertRequest request, CancellationToken ct)
    {
        await tools.SubmitAlertAsync(id, RiderId, request, ct);
        return NoContent();
    }
}
