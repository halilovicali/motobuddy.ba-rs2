using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class AccountService(
    MotobuddyDbContext db, IPasswordHasher<Rider> passwordHasher, TimeProvider clock)
{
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

    public async Task<Profile?> AuthenticateAsync(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToUpperInvariant();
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
        return ToProfile(rider);
    }

    public async Task<Profile> ProfileAsync(int riderId, CancellationToken ct) =>
        ToProfile(await FindRiderAsync(riderId, ct));

    public async Task<RiderSummary> GetRiderAsync(int riderId, int viewerId, CancellationToken ct)
    {
        var rider = await db.Riders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == riderId && x.IsActive
            && !db.BlockedPeers(viewerId).Contains(x.Id), ct) ?? throw ServiceException.Missing("Rider not found.");
        return new(rider.Id, rider.DisplayName, rider.MotorcycleType, rider.Interests);
    }

    public async Task<Profile> UpdateAsync(int riderId, UpdateProfileRequest request, CancellationToken ct)
    {
        var rider = await FindRiderAsync(riderId, ct);
        rider.DisplayName = request.DisplayName.Trim();
        rider.MotorcycleType = request.MotorcycleType?.Trim();
        rider.Interests = request.Interests?.Trim();
        await db.SaveChangesAsync(ct);
        return ToProfile(rider);
    }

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

    private static Profile ToProfile(Rider rider) =>
        new(rider.Id, rider.Email, rider.DisplayName, rider.MotorcycleType, rider.Interests, rider.Role);
}
