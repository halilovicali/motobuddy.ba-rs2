using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Motobuddy.Services.Database.Migrations;

namespace Motobuddy.Services.Database;

public static class DevelopmentDatabase
{
    public static async Task InitializeSqliteAsync(MotobuddyDbContext db, CancellationToken ct)
    {
        if (await db.Database.EnsureCreatedAsync(ct))
            return;

        // Phase 1 used EnsureCreated for SQLite, so those databases have no migration history.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var hasCommunitySchema = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM pragma_table_info('Rides') WHERE name = 'IsHidden'").SingleAsync(ct);
        if (hasCommunitySchema == 0)
            await ApplyAsync(db, new RiderCommunity(), ct);

        var hasAdministration = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = 'ContentReports'").SingleAsync(ct);
        if (hasAdministration == 0)
            await ApplyAsync(db, new Administration(), ct);
        var hasRiderTools = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = 'VerifiedReviews'").SingleAsync(ct);
        if (hasRiderTools == 0)
            await ApplyAsync(db, new RiderTools(), ct);
        var hasRecommendations = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = 'RecommendationVersions'").SingleAsync(ct);
        if (hasRecommendations == 0)
            await ApplyAsync(db, new RouteRecommendations(), ct);
        await transaction.CommitAsync(ct);
    }

    private static async Task ApplyAsync(MotobuddyDbContext db, Migration migration, CancellationToken ct)
    {
        migration.ActiveProvider = "Microsoft.EntityFrameworkCore.Sqlite";
        var generator = db.GetService<IMigrationsSqlGenerator>();
        var model = db.GetService<IDesignTimeModel>().Model;
        foreach (var command in generator.Generate(migration.UpOperations, model))
            await db.Database.ExecuteSqlRawAsync(command.CommandText, ct);
    }
}
