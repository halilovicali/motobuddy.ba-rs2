using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Services;

namespace Motobuddy.WebAPI.Controllers;

[Route("api/accounts")]
public sealed class AccountsController(AccountService accounts, TokenService tokens) : RiderControllerBase
{
    [AllowAnonymous, EnableRateLimiting("credentials"), HttpPost("register")]
    public async Task<ActionResult<Profile>> Register(RegisterRequest request, CancellationToken ct)
    {
        var profile = await accounts.RegisterAsync(request, ct);
        return CreatedAtAction(nameof(GetRider), new { id = profile.Id }, profile);
    }

    [AllowAnonymous, EnableRateLimiting("credentials"), HttpPost("login")]
    public async Task<ActionResult<TokenResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var profile = await accounts.AuthenticateAsync(request, ct);
        if (profile is null)
            return Problem(statusCode: 401, detail: "The credentials are invalid or the account is unavailable.");
        return tokens.Issue(profile);
    }

    [HttpGet("me")]
    public Task<Profile> Me(CancellationToken ct) => accounts.ProfileAsync(RiderId, ct);

    [HttpPut("me")]
    public Task<Profile> Update(UpdateProfileRequest request, CancellationToken ct) =>
        accounts.UpdateAsync(RiderId, request, ct);

    [HttpGet("{id:int}")]
    public Task<RiderSummary> GetRider(int id, CancellationToken ct) => accounts.GetRiderAsync(id, RiderId, ct);
}
