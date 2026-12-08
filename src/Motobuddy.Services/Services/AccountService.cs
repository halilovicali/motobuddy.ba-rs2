using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class AccountService(
    MotobuddyDbContext db, IPasswordHasher<Rider> passwordHasher, TimeProvider clock,
    RecoveryEmail emailSender, IConfiguration configuration, ILogger<AccountService> logger)
{
    private readonly bool evaluationAccounts = configuration.GetValue<bool>("Evaluation:Seed");
    public async Task<Profile> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim();
        var rider = new Rider
        {
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            DisplayName = request.DisplayName.Trim(),
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        rider.PasswordHash = passwordHasher.HashPassword(rider, request.Password);
        db.Riders.Add(rider);
        await SaveNewRiderAsync(ct);
        return ToProfile(rider);
    }

    public async Task<(Profile Profile, Guid CredentialStamp)?> AuthenticateAsync(LoginRequest request, CancellationToken ct)
    {
        var login = request.Email.Trim();
        var email = evaluationAccounts && login is "desktop" or "mobile"
            ? EvaluationSeed.Email(login).ToUpperInvariant()
            : login.ToUpperInvariant();
        var rider = await db.Riders.SingleOrDefaultAsync(x => x.NormalizedEmail == email, ct);
        if (rider is null)
            return null;

        var result = passwordHasher.VerifyHashedPassword(rider, rider.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
            return null;
        if (!rider.IsActive)
        {
            if (rider.SuspendedUntil is DateTime until && until <= clock.GetUtcNow().UtcDateTime)
            {
                await db.Riders.Where(x => x.Id == rider.Id && !x.IsActive && x.SuspendedUntil == until)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(x => x.IsActive, true)
                        .SetProperty(x => x.SuspendedUntil, (DateTime?)null), ct);
                await db.Entry(rider).ReloadAsync(ct);
            }
            if (!rider.IsActive)
            {
                var notice = await db.AccountNotices.Where(x => x.RiderId == rider.Id && x.Text.StartsWith("Account action:"))
                    .OrderByDescending(x => x.Id).Select(x => x.Text).FirstOrDefaultAsync(ct);
                throw ServiceException.Forbidden(notice ?? "This account is unavailable.");
            }
        }
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            rider.PasswordHash = passwordHasher.HashPassword(rider, request.Password);
            await db.SaveChangesAsync(ct);
        }
        return (ToProfile(rider, await HasPhotoAsync(rider.Id, ct)), rider.CredentialStamp);
    }

    public async Task<Profile> ProfileAsync(int riderId, CancellationToken ct) =>
        ToProfile(await FindRiderAsync(riderId, ct), await HasPhotoAsync(riderId, ct));

    public async Task<RiderSummary> GetRiderAsync(int riderId, int viewerId, CancellationToken ct)
    {
        var rider = await db.Riders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == riderId && x.IsActive
            && !db.BlockedPeers(viewerId).Contains(x.Id), ct) ?? throw ServiceException.Missing("Rider not found.");
        return new(rider.Id, rider.DisplayName, rider.MotorcycleType, rider.Interests, await HasPhotoAsync(riderId, ct));
    }

    public async Task<Profile> UpdateAsync(int riderId, UpdateProfileRequest request, CancellationToken ct)
    {
        var rider = await FindRiderAsync(riderId, ct);
        rider.DisplayName = request.DisplayName.Trim();
        rider.MotorcycleType = request.MotorcycleType?.Trim();
        rider.Interests = request.Interests?.Trim();
        await db.SaveChangesAsync(ct);
        return ToProfile(rider, await HasPhotoAsync(riderId, ct));
    }

    public async Task SignOutAsync(int riderId, Guid sessionId, DateTime expiresAt, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await db.RevokedSessions.Where(x => x.ExpiresAt < now.AddMinutes(-1)).ExecuteDeleteAsync(ct);
        db.RevokedSessions.Add(new RevokedSession { Id = sessionId, RiderId = riderId, ExpiresAt = expiresAt });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation()) { }
    }

    public async Task ChangePasswordAsync(int riderId, ChangePasswordRequest request, CancellationToken ct)
    {
        if (request.NewPassword != request.ConfirmPassword)
            throw ServiceException.Invalid("The new passwords must match.");
        var rider = await FindRiderAsync(riderId, ct);
        if (passwordHasher.VerifyHashedPassword(rider, rider.PasswordHash, request.CurrentPassword)
            == PasswordVerificationResult.Failed)
            throw ServiceException.Invalid("The current password is incorrect.");
        SetPassword(rider, request.NewPassword);
        await db.SaveChangesAsync(ct);
    }

    public async Task RequestRecoveryAsync(string email, CancellationToken ct)
    {
        var normalized = email.Trim().ToUpperInvariant();
        var rider = await db.Riders.AsNoTracking().SingleOrDefaultAsync(x => x.NormalizedEmail == normalized && x.IsActive, ct);
        if (rider is null || !emailSender.IsConfigured) return;

        var now = clock.GetUtcNow().UtcDateTime;
        var expiry = now.AddMinutes(20);
        if (await db.PasswordRecoveries.AnyAsync(x => x.RiderId == rider.Id && x.ExpiresAt > expiry.AddMinutes(-1), ct))
            return;
        await db.PasswordRecoveries.Where(x => x.ExpiresAt <= now).ExecuteDeleteAsync(ct);
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        db.PasswordRecoveries.Add(new PasswordRecovery
        {
            Id = Digest(code), RiderId = rider.Id, CredentialStamp = rider.CredentialStamp, ExpiresAt = expiry
        });
        await db.SaveChangesAsync(ct);
        try { await emailSender.SendAsync(rider.Email, code, ct); }
        catch (System.Net.Mail.SmtpException ex)
        {
            logger.LogError(ex, "Could not send a password recovery email for rider {RiderId}.", rider.Id);
        }
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        if (request.NewPassword != request.ConfirmPassword)
            throw ServiceException.Invalid("The new passwords must match.");
        var digest = Digest(request.Code.ToUpperInvariant());
        var now = clock.GetUtcNow().UtcDateTime;
        var recovery = await db.PasswordRecoveries.Include(x => x.Rider).SingleOrDefaultAsync(x =>
            x.Id == digest && x.ExpiresAt > now && x.Rider.IsActive && x.Rider.CredentialStamp == x.CredentialStamp, ct)
            ?? throw ServiceException.Invalid("The recovery code is invalid or expired. Request a new code.");
        SetPassword(recovery.Rider, request.NewPassword);
        db.PasswordRecoveries.Remove(recovery);
        await db.SaveChangesAsync(ct);
    }

    private void SetPassword(Rider rider, string password)
    {
        rider.PasswordHash = passwordHasher.HashPassword(rider, password);
        rider.CredentialStamp = Guid.NewGuid();
    }

    private static string Digest(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    public async Task BootstrapAdministratorAsync(string email, string password, CancellationToken ct)
    {
        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email)
            || email.Length > 254 || password.Length is < 8 or > 128)
            throw new InvalidOperationException("Configure a valid administrator email and a password of 8 to 128 characters.");

        if (await db.Riders.AnyAsync(x => x.Role == UserRole.Administrator, ct))
            return;

        var rider = new Rider
        {
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            DisplayName = "Administrator",
            Role = UserRole.Administrator,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        rider.PasswordHash = passwordHasher.HashPassword(rider, password);
        db.Riders.Add(rider);
        await SaveNewRiderAsync(ct);
    }

    private async Task SaveNewRiderAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw ServiceException.Conflict("An account with this email already exists.");
        }
    }

    private async Task<Rider> FindRiderAsync(int riderId, CancellationToken ct) =>
        await db.Riders.SingleOrDefaultAsync(x => x.Id == riderId && x.IsActive, ct)
            ?? throw ServiceException.Missing("Rider not found.");

    private Task<bool> HasPhotoAsync(int id, CancellationToken ct) =>
        db.RiderPhotos.AnyAsync(x => x.RiderId == id, ct);

    private static Profile ToProfile(Rider rider, bool hasPhoto = false) =>
        new(rider.Id, rider.Email, rider.DisplayName, rider.MotorcycleType, rider.Interests, rider.Role, hasPhoto);
}
