using Microsoft.AspNetCore.Mvc;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Services;

namespace Motobuddy.WebAPI.Controllers;

[Route("api/routes")]
public sealed class RoutesController(RouteService routes, OsrmRoutingService routing) : RiderControllerBase
{
    [HttpGet]
    public Task<PageResult<RouteSummary>> Search([FromQuery] RouteSearch filter, CancellationToken ct) =>
        routes.SearchAsync(RiderId, filter, ct);

    [HttpGet("mine")]
    public Task<PageResult<RouteSummary>> Mine([FromQuery] PageQuery page, CancellationToken ct) =>
        routes.MyRoutesAsync(RiderId, page, ct);

    [HttpGet("favorites")]
    public Task<PageResult<RouteSummary>> Favorites([FromQuery] PageQuery page, CancellationToken ct) =>
        routes.FavoritesAsync(RiderId, page, ct);

    [HttpPost("plan")]
    public Task<PlannedPath> Plan(RoutePlanRequest request, CancellationToken ct) => routing.PlanAsync(request.Waypoints, ct);

    [HttpGet("{id:int}")]
    public Task<RouteDetails> Get(int id, CancellationToken ct) => routes.GetAsync(id, RiderId, ct);

    [HttpPost]
    public async Task<ActionResult<RouteDetails>> Create(RouteRequest request, CancellationToken ct)
    {
        var id = await routes.SaveAsync(null, RiderId, request, ct);
        return CreatedAtAction(nameof(Get), new { id }, await routes.GetAsync(id, RiderId, ct));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult> Update(int id, RouteRequest request, CancellationToken ct)
    {
        await routes.SaveAsync(id, RiderId, request, ct);
        return NoContent();
    }

    [HttpGet("{id:int}/ratings")]
    public Task<PageResult<RouteRatingResponse>> Ratings(int id, [FromQuery] PageQuery page, CancellationToken ct) =>
        routes.RatingsAsync(id, RiderId, page, ct);

    [HttpPut("{id:int}/rating")]
    public async Task<IActionResult> Rate(int id, RouteRatingRequest request, CancellationToken ct)
    {
        await routes.RateAsync(id, RiderId, request, ct);
        return NoContent();
    }

    [HttpPut("{id:int}/favorite"), HttpDelete("{id:int}/favorite")]
    public async Task<IActionResult> Favorite(int id, CancellationToken ct)
    {
        await routes.SetFavoriteAsync(id, RiderId, HttpMethods.IsPut(Request.Method), ct);
        return NoContent();
    }
}
