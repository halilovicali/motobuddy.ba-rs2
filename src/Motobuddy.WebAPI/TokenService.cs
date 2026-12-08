using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Motobuddy.Model.Responses;

namespace Motobuddy.WebAPI;

public sealed record JwtOptions(string Key)
{
    public const string Issuer = "motobuddy.ba";
    public const string Audience = "motobuddy.ba-clients";
    public const string CredentialStampClaim = "credential_stamp";

    public static JwtOptions From(IConfiguration config)
    {
        var key = config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32)
            throw new InvalidOperationException("Configure Jwt:Key with at least 32 bytes of signing material.");
        return new(key);
    }
}

public sealed class TokenService(JwtOptions options, TimeProvider clock)
{
    public TokenResponse Issue(Profile profile, Guid credentialStamp)
    {
        var now = clock.GetUtcNow();
        var expiry = now.AddHours(1);
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(JwtOptions.Issuer, JwtOptions.Audience,
            [
                new Claim(JwtRegisteredClaimNames.Sub, profile.Id.ToString(CultureInfo.InvariantCulture)),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("D")),
                new Claim(JwtOptions.CredentialStampClaim, credentialStamp.ToString("D"))
            ],
            now.UtcDateTime, expiry.UtcDateTime, credentials);
        return new(new JwtSecurityTokenHandler().WriteToken(token), expiry, profile);
    }
}
