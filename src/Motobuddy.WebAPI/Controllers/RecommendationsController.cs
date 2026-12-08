using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Motobuddy.Model;
using Motobuddy.Model.Responses;
using Motobuddy.Model.Requests;
using Motobuddy.Services.Recommendations;

namespace Motobuddy.WebAPI.Controllers;

[Route("api/recommendations")]
public sealed class RecommendationsController(RecommendationService recommendations) : RiderControllerBase
{
    [HttpGet]
    public Task<RecommendationsResponse> Get([FromQuery, Range(1, 50)] int take = 20, CancellationToken ct = default) =>
        recommendations.RecommendAsync(RiderId, take, ct);

    [HttpPut("{kind}/{id:int}/dismiss")]
    public async Task<IActionResult> Dismiss(string kind, int id, CancellationToken ct)
    {
        await recommendations.DismissAsync(RiderId, kind, id, ct);
        return NoContent();
    }
}

[Authorize(Roles = nameof(UserRole.Administrator))]
[Route("api/admin/recommendations")]
public sealed class RecommendationAdministrationController(RecommendationService recommendations) : RiderControllerBase
{
    [HttpGet]
    public Task<RecommendationDashboard> Dashboard([FromQuery] PageQuery page, CancellationToken ct) => recommendations.DashboardAsync(page, ct);

    [HttpPost("train")]
    public async Task<IActionResult> Train(CancellationToken ct) =>
        Accepted(await recommendations.RequestAsync(RiderId, ct));

    [HttpPut("{id:int}/activate")]
    public async Task<IActionResult> Activate(int id, CancellationToken ct)
    {
        await recommendations.ActivateAsync(RiderId, id, ct);
        return NoContent();
    }
}
