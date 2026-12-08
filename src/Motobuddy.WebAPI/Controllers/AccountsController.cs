using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Services;

namespace Motobuddy.WebAPI.Controllers;

[Route("api/accounts")]
public sealed class AccountsController(AccountService accounts, TokenService tokens, ImageService images) : RiderControllerBase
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
        var account = await accounts.AuthenticateAsync(request, ct);
        if (account is not { } authenticated)
            return Problem(statusCode: 401, detail: "The credentials are invalid or the account is unavailable.");
        return tokens.Issue(authenticated.Profile, authenticated.CredentialStamp);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> SignOut(CancellationToken ct)
    {
        var sessionId = Guid.Parse(User.FindFirst(JwtRegisteredClaimNames.Jti)!.Value);
        var expires = long.Parse(User.FindFirst(JwtRegisteredClaimNames.Exp)!.Value, CultureInfo.InvariantCulture);
        await accounts.SignOutAsync(RiderId, sessionId, DateTimeOffset.FromUnixTimeSeconds(expires).UtcDateTime, ct);
        return NoContent();
    }

    [AllowAnonymous, EnableRateLimiting("credentials"), HttpPost("login/recovery")]
    public async Task<IActionResult> RequestRecovery(RequestPasswordRecovery request, CancellationToken ct)
    {
        await accounts.RequestRecoveryAsync(request.Email, ct);
        return Accepted();
    }

    [AllowAnonymous, EnableRateLimiting("credentials"), HttpPost("login/reset")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        await accounts.ResetPasswordAsync(request, ct);
        return NoContent();
    }

    [HttpPut("me/password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await accounts.ChangePasswordAsync(RiderId, request, ct);
        return NoContent();
    }

    [HttpGet("me")]
    public Task<Profile> Me(CancellationToken ct) => accounts.ProfileAsync(RiderId, ct);

    [HttpPut("me")]
    public Task<Profile> Update(UpdateProfileRequest request, CancellationToken ct) =>
        accounts.UpdateAsync(RiderId, request, ct);

    [HttpGet("{id:int}")]
    public Task<RiderSummary> GetRider(int id, CancellationToken ct) => accounts.GetRiderAsync(id, RiderId, ct);

    [HttpGet("{id:int}/photo")]
    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> RiderPhoto(int id, CancellationToken ct) =>
        File(await images.RiderPhotoAsync(id, RiderId, User.IsInRole(nameof(UserRole.Administrator)), ct), "image/jpeg");

    [HttpPut("me/photo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImageService.FileLimit + 16 * 1024)]
    public async Task<IActionResult> SavePhoto([FromForm] PhotoForm request, CancellationToken ct)
    {
        await using var stream = request.Photo.OpenReadStream();
        await images.SaveRiderPhotoAsync(RiderId, stream, request.Photo.ContentType, ct);
        return NoContent();
    }

    [HttpDelete("me/photo")]
    public async Task<IActionResult> RemovePhoto(CancellationToken ct)
    {
        await images.RemoveRiderPhotoAsync(RiderId, ct);
        return NoContent();
    }
}
