using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Services;

namespace Motobuddy.WebAPI.Controllers;

[Route("api/community")]
public sealed class CommunityController(CommunityService community) : RiderControllerBase
{
    [HttpGet("feed")]
    public Task<CommunityFeed> Feed(CancellationToken ct) => community.FeedAsync(RiderId, ct);

    [HttpGet("riders")]
    public Task<PageResult<CommunityRider>> Riders(
        [FromQuery, StringLength(80)] string? name, [FromQuery] PageQuery page, CancellationToken ct) =>
        community.SearchRidersAsync(RiderId, name, page, ct);

    [HttpGet("riders/{id:int}")]
    public Task<CommunityRider> Rider(int id, CancellationToken ct) => community.GetRiderAsync(RiderId, id, ct);

    [HttpGet("blocked")]
    public Task<PageResult<BlockedRider>> Blocked([FromQuery] SearchPage page, CancellationToken ct) => community.BlockedAsync(RiderId, page, ct);

    [HttpPut("riders/{id:int}/follow"), HttpDelete("riders/{id:int}/follow")]
    public async Task<IActionResult> Follow(int id, CancellationToken ct)
    {
        await community.FollowAsync(RiderId, id, HttpMethods.IsPut(Request.Method), ct);
        return NoContent();
    }

    [HttpPut("riders/{id:int}/block"), HttpDelete("riders/{id:int}/block")]
    public async Task<IActionResult> Block(int id, CancellationToken ct)
    {
        await community.BlockAsync(RiderId, id, HttpMethods.IsPut(Request.Method), ct);
        return NoContent();
    }

    [HttpGet("content/{kind}/{id:int}")]
    public Task<DiscussionResponse> Discussion(string kind, int id, [FromQuery] PageQuery page, CancellationToken ct) =>
        community.DiscussionAsync(RiderId, kind, id, page, ct);

    [HttpPost("content/{kind}/{id:int}/comments")]
    public async Task<IActionResult> Comment(string kind, int id, CommentRequest request, CancellationToken ct)
    {
        await community.CommentAsync(RiderId, kind, id, request, ct);
        return NoContent();
    }

    [HttpDelete("content/{kind}/{id:int}/comments/{commentId:int}")]
    public async Task<IActionResult> DeleteComment(string kind, int id, int commentId, CancellationToken ct)
    {
        await community.DeleteCommentAsync(RiderId, kind, id, commentId, ct);
        return NoContent();
    }

    [HttpPut("content/{kind}/{id:int}/reaction"), HttpDelete("content/{kind}/{id:int}/reaction")]
    public async Task<IActionResult> React(string kind, int id, CancellationToken ct)
    {
        await community.ReactAsync(RiderId, kind, id, HttpMethods.IsPut(Request.Method), ct);
        return NoContent();
    }

    [HttpGet("conversations")]
    public Task<PageResult<ConversationResponse>> Conversations([FromQuery] PageQuery page, CancellationToken ct) =>
        community.ConversationsAsync(RiderId, page, ct);

    [HttpGet("conversations/{kind}/{id:int}")]
    public Task<PageResult<MessageResponse>> Messages(string kind, int id, [FromQuery] PageQuery page, CancellationToken ct) =>
        community.MessagesAsync(RiderId, kind, id, page, ct);

    [HttpPost("conversations/{kind}/{id:int}")]
    public async Task<IActionResult> Send(string kind, int id, MessageRequest request, CancellationToken ct)
    {
        await community.SendAsync(RiderId, kind, id, request, ct);
        return NoContent();
    }

    [HttpPost("conversations/{kind}/{id:int}/messages/{messageId:int}/report")]
    public async Task<IActionResult> Report(string kind, int id, int messageId, MessageReportRequest request, CancellationToken ct)
    {
        await community.ReportAsync(RiderId, kind, id, messageId, request, ct);
        return NoContent();
    }
}
