using Microsoft.AspNetCore.Mvc;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Services;

namespace Motobuddy.WebAPI.Controllers;

[Route("api/notifications")]
public sealed class NotificationsController(NotificationService notifications) : RiderControllerBase
{
    [HttpGet]
    public Task<PageResult<NotificationResponse>> List([FromQuery] PageQuery page, CancellationToken ct) =>
        notifications.ListAsync(RiderId, page, ct);

    [HttpPut("{id:int}/read")]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct)
    {
        await notifications.MarkReadAsync(id, RiderId, ct);
        return NoContent();
    }
}
