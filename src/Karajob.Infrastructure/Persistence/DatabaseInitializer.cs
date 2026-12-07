using Karajob.Infrastructure.Persistence.DataPatches;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Persistence;

public class DatabaseInitializer(
  IDbContextFactory<KarajobDbContext> contextFactory,
  DataPatchRunner dataPatchRunner,
  DatabaseOptions options,
  TimeProvider timeProvider,
  ILogger<DatabaseInitializer> logger)
{
  public const string BackupsFolderName = "backups";

  public async Task InitializeAsync(CancellationToken cancellationToken = default)
  {
    var databasePath = options.Provider == DatabaseOptions.SqliteProvider
      ? Path.GetFullPath(new SqliteConnectionStringBuilder(options.ConnectionString).DataSource)
      : null;
    // Checked before the first connection: opening one creates an empty file.
    var databaseExisted = databasePath is not null && File.Exists(databasePath);
    if (databasePath is not null)
    {
      Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
    }

    await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
    var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
    string? backupPath = null;
    if (pending.Count == 0)
    {
      logger.LogInformation("Database is up to date, no pending migrations");
    }
    else
    {
      backupPath = databaseExisted ? Backup(databasePath!, pending[^1]) : null;
      logger.LogInformation("Applying {Count} migration(s): {Migrations}", pending.Count, string.Join(", ", pending));
      try
      {
        await context.Database.MigrateAsync(cancellationToken);
      }
      catch (Exception exception)
      {
        var message = backupPath is null
          ? "Database migration failed. No backup was taken because the database is new."
          : $"Database migration failed. Restore the backup from '{backupPath}'.";
        logger.LogCritical(exception, "{Message}", message);
        throw new DatabaseMigrationException(message, backupPath, exception);
      }
    }

    try
    {
      await dataPatchRunner.RunAsync(context, cancellationToken);
    }
    catch (Exception exception)
    {
      var message = backupPath is null
        ? "Data patch failed."
        : $"Data patch failed. Restore the backup from '{backupPath}'.";
      logger.LogCritical(exception, "{Message}", message);
      throw;
    }

    if (options.Provider == DatabaseOptions.SqliteInMemoryProvider)
    {
      await DevelopmentSeed.SeedAsync(context, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
      logger.LogInformation("Seeded in-memory database with development data");
    }
  }

  private string Backup(string databasePath, string targetMigration)
  {
    var backupsDirectory = Path.Combine(Path.GetDirectoryName(databasePath)!, BackupsFolderName);
    Directory.CreateDirectory(backupsDirectory);
    var timestamp = timeProvider.GetUtcNow().UtcDateTime.ToString("yyyyMMdd-HHmmss");
    var backupPath = Path.Combine(backupsDirectory, $"{timestamp}-before-{targetMigration}.db");
    SqliteBackup.Copy(options.ConnectionString!, backupPath);

    logger.LogInformation("Backed up database to {BackupPath}", backupPath);
    return backupPath;
  }
}
