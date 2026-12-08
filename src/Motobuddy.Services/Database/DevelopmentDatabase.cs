using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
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
        var hasAccountSecurity = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = 'RevokedSessions'").SingleAsync(ct);
        if (hasAccountSecurity == 0)
            await ApplyAsync(db, new AccountSecurity(), ct);
        var hasRegion = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM pragma_table_info('Routes') WHERE name = 'RegionId'").SingleAsync(ct);
        if (hasRegion == 0)
            await ApplyAsync(db, new RouteRegions(), ct);
        var hasParticipationHistory = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = 'ParticipationEvents'").SingleAsync(ct);
        if (hasParticipationHistory == 0)
            await ApplyAsync(db, new RideScheduleAndHistory(), ct);
        var hasImages = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = 'RiderPhotos'").SingleAsync(ct);
        if (hasImages == 0)
            await ApplyAsync(db, new ProfileAndAnnouncementImages(), ct);
        var hasTopics = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM pragma_table_info('Tickets') WHERE name = 'CategoryId'").SingleAsync(ct);
        if (hasTopics == 0)
            await ApplyAsync(db, new SupportTopics(), ct);
        var hasReferenceIntegrity = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'index' AND name = 'IX_Audit_AdministratorId'").SingleAsync(ct);
        if (hasReferenceIntegrity == 0)
            await AddLegacyReferenceIntegrityAsync(db, ct);
        await transaction.CommitAsync(ct);
    }

    private static async Task AddLegacyReferenceIntegrityAsync(MotobuddyDbContext db, CancellationToken ct)
    {
        var migration = new ReferenceIntegrity { ActiveProvider = "Microsoft.EntityFrameworkCore.Sqlite" };
        var generator = db.GetService<IMigrationsSqlGenerator>();
        var model = db.GetService<IDesignTimeModel>().Model;
        foreach (var command in generator.Generate(migration.UpOperations.OfType<CreateIndexOperation>().ToArray(), model))
            await db.Database.ExecuteSqlRawAsync(command.CommandText, ct);

        // SQLite cannot add a table-level foreign key in place. Triggers preserve the same checks
        // on upgraded development databases while new databases use the EF foreign keys directly.
        foreach (var foreignKey in migration.UpOperations.OfType<AddForeignKeyOperation>())
        {
            var child = Quote(foreignKey.Table);
            var parent = Quote(foreignKey.PrincipalTable);
            var value = Quote(foreignKey.Columns.Single());
            var key = Quote(foreignKey.PrincipalColumns!.Single());
            var check = $"SELECT COUNT(*) AS Value FROM {child} AS c WHERE c.{value} IS NOT NULL " +
                $"AND NOT EXISTS (SELECT 1 FROM {parent} AS p WHERE p.{key} = c.{value})";
            var invalid = await db.Database.SqlQueryRaw<int>(check).SingleAsync(ct);
            if (invalid > 0)
                throw new InvalidOperationException($"Cannot add the relationship because {foreignKey.Table}.{foreignKey.Columns[0]} contains an invalid reference.");

            var name = foreignKey.Name;
            var sql = $"""
                CREATE TRIGGER {Quote(name + "_Insert")} BEFORE INSERT ON {child}
                WHEN NEW.{value} IS NOT NULL AND NOT EXISTS (SELECT 1 FROM {parent} WHERE {key} = NEW.{value})
                BEGIN SELECT RAISE(ABORT, 'A related record does not exist.'); END;

                CREATE TRIGGER {Quote(name + "_Update")} BEFORE UPDATE OF {value} ON {child}
                WHEN NEW.{value} IS NOT NULL AND NOT EXISTS (SELECT 1 FROM {parent} WHERE {key} = NEW.{value})
                BEGIN SELECT RAISE(ABORT, 'A related record does not exist.'); END;

                CREATE TRIGGER {Quote(name + "_RestrictDelete")} BEFORE DELETE ON {parent}
                WHEN EXISTS (SELECT 1 FROM {child} WHERE {value} = OLD.{key})
                BEGIN SELECT RAISE(ABORT, 'This record is still in use.'); END;

                CREATE TRIGGER {Quote(name + "_RestrictUpdate")} BEFORE UPDATE OF {key} ON {parent}
                WHEN NEW.{key} != OLD.{key} AND EXISTS (SELECT 1 FROM {child} WHERE {value} = OLD.{key})
                BEGIN SELECT RAISE(ABORT, 'This record is still in use.'); END;
                """;
            await db.Database.ExecuteSqlRawAsync(sql, ct);
        }
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";

    private static async Task ApplyAsync(MotobuddyDbContext db, Migration migration, CancellationToken ct)
    {
        migration.ActiveProvider = "Microsoft.EntityFrameworkCore.Sqlite";
        var generator = db.GetService<IMigrationsSqlGenerator>();
        var model = db.GetService<IDesignTimeModel>().Model;
        foreach (var command in generator.Generate(migration.UpOperations, model))
            await db.Database.ExecuteSqlRawAsync(command.CommandText, ct);
    }
}
