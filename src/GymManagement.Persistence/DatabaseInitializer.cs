using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace GymManagementApi;

public static class DatabaseInitializer
{
    private const string BaselineSuffix = "_InitialBaseline";

    /// <summary>
    /// Applies pending migrations, first adopting a database that predates migrations.
    /// Errors propagate: the application must not run against a half-upgraded schema.
    /// </summary>
    public static async Task MigrateAsync(AppDbContext db, ILogger logger)
    {
        if (await IsLegacyAsync(db))
        {
            logger.LogWarning("Database predates migrations: upgrading it and recording the baseline. Make sure a backup exists.");
            await AdoptLegacyAsync(db);
        }

        await db.Database.MigrateAsync();
    }

    private static async Task<bool> IsLegacyAsync(AppDbContext db)
    {
        if (!await db.GetService<IRelationalDatabaseCreator>().ExistsAsync()) return false;
        return await db.Database
            .SqlQueryRaw<bool>("SELECT (to_regclass('\"Users\"') IS NOT NULL AND to_regclass('\"__EFMigrationsHistory\"') IS NULL) AS \"Value\"")
            .SingleAsync();
    }

    private static async Task AdoptLegacyAsync(AppDbContext db)
    {
        var baseline = db.Database.GetMigrations().Single(m => m.EndsWith(BaselineSuffix, StringComparison.Ordinal));
        var history = db.GetService<IHistoryRepository>();

        await using var transaction = await db.Database.BeginTransactionAsync();
        // The upgrade script contains no parameters; braces would be read as placeholders, and it has none.
        await db.Database.ExecuteSqlRawAsync(LegacySchema.UpgradeSql);
        await db.Database.ExecuteSqlRawAsync(history.GetCreateIfNotExistsScript());
        await db.Database.ExecuteSqlRawAsync(history.GetInsertScript(new HistoryRow(baseline, ProductInfo.GetVersion())));
        await transaction.CommitAsync();
    }
}
