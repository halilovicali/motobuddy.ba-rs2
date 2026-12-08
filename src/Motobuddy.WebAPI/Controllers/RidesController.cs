using Microsoft.AspNetCore.Mvc;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Services;

namespace Motobuddy.WebAPI.Controllers;

[Route("api/rides")]
public sealed class RidesController(RideService rides) : RiderControllerBase
{
    [HttpGet]
    public Task<PageResult<RideSummary>> Upcoming([FromQuery] RideSearch page, CancellationToken ct) =>
        rides.UpcomingAsync(RiderId, page, ct);

    [HttpGet("mine")]
    public Task<PageResult<RideSummary>> Mine([FromQuery] PageQuery page, CancellationToken ct) =>
        rides.MyRidesAsync(RiderId, page, ct);

    [HttpGet("{id:int}")]
    public Task<RideDetails> Get(int id, CancellationToken ct) => rides.GetAsync(id, RiderId, ct);

    [HttpGet("{id:int}/path")]
    public Task<PlannedPath> Path(int id, CancellationToken ct) => rides.GetRoutePathAsync(id, RiderId, ct);

    [HttpPost]
    public async Task<ActionResult<RideDetails>> Create(RideRequest request, CancellationToken ct)
    {
        var id = await rides.SaveAsync(null, RiderId, request, ct);
        return CreatedAtAction(nameof(Get), new { id }, await rides.GetAsync(id, RiderId, ct));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, RideRequest request, CancellationToken ct)
    {
        await rides.SaveAsync(id, RiderId, request, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        await rides.CancelAsync(id, RiderId, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/registration")]
    public async Task<ActionResult<RegistrationResponse>> Join(int id, CancellationToken ct) =>
        new RegistrationResponse(await rides.JoinAsync(id, RiderId, ct));

    [HttpDelete("{id:int}/registration")]
    public async Task<IActionResult> Withdraw(int id, CancellationToken ct)
    {
        await rides.WithdrawAsync(id, RiderId, ct);
        return NoContent();
    }

    [HttpGet("{id:int}/participants")]
    public Task<PageResult<ParticipantResponse>> Participants(int id, [FromQuery] PageQuery page, CancellationToken ct) =>
        rides.ParticipantsAsync(id, RiderId, page, ct);

    [HttpPut("{id:int}/participants/{participantId:int}")]
    public async Task<IActionResult> Decide(int id, int participantId, ParticipationDecisionRequest request, CancellationToken ct)
    {
        await rides.DecideAsync(id, RiderId, participantId, request, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}/participants/{participantId:int}")]
    public async Task<IActionResult> Remove(int id, int participantId, CancellationToken ct)
    {
        await rides.RemoveAsync(id, RiderId, participantId, ct);
        return NoContent();
    }

    [HttpGet("{id:int}/participants/{participantId:int}/history")]
    public Task<PageResult<ParticipationEventResponse>> RegistrationHistory(int id, int participantId,
        [FromQuery] PageQuery page, CancellationToken ct) => rides.RegistrationHistoryAsync(id, RiderId, participantId, page, ct);

    [HttpGet("{id:int}/weather")]
    public async Task<IActionResult> Weather(int id, CancellationToken ct) =>
        Ok(new { Forecast = await rides.WeatherAsync(id, RiderId, ct) });

    [HttpGet("{id:int}/attendance")]
    public Task<PageResult<AttendanceResponse>> Attendance(int id, [FromQuery] SearchPage page, CancellationToken ct) =>
        rides.AttendanceAsync(id, RiderId, page, ct);

    [HttpPost("{id:int}/complete")]
    public async Task<IActionResult> Complete(int id, AttendanceRequest request, CancellationToken ct)
    {
        await rides.CompleteAsync(id, RiderId, request, ct);
        return NoContent();
    }

    [HttpGet("{id:int}/verified-reviews")]
    public Task<PageResult<VerifiedReviewResponse>> Reviews(int id, [FromQuery] PageQuery page, CancellationToken ct) =>
        rides.VerifiedReviewsAsync(id, RiderId, page, ct);

    [HttpPost("{id:int}/verified-reviews")]
    public async Task<IActionResult> Review(int id, RouteRatingRequest request, CancellationToken ct)
    {
        await rides.ReviewAsync(id, RiderId, request, ct);
        return NoContent();
    }

    public record RegistrationResponse(ParticipationStatus Status);
}
