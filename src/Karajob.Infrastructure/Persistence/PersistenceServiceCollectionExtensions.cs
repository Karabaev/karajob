using Karajob.Application.Persistence;
using Karajob.Application.Transfer;
using Karajob.Infrastructure.Persistence.DataPatches;
using Karajob.Infrastructure.Transfer;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Karajob.Infrastructure.Persistence;

public static class PersistenceServiceCollectionExtensions
{
  public static IServiceCollection AddKarajobPersistence(this IServiceCollection services, DatabaseOptions options)
  {
    switch (options.Provider)
    {
      case DatabaseOptions.SqliteProvider:
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ConnectionString);
        AddSqliteContextFactory(services, options.ConnectionString, keepAlive: false);
        break;
      case DatabaseOptions.SqliteInMemoryProvider:
        var connectionString = new SqliteConnectionStringBuilder
        {
          // Unique per registration so parallel hosts (e.g. test factories) never share data.
          DataSource = $"karajob-{Guid.NewGuid():N}",
          Mode = SqliteOpenMode.Memory,
          Cache = SqliteCacheMode.Shared,
        }.ToString();
        services.AddSingleton(_ => new InMemoryDatabaseKeepAlive(connectionString));
        AddSqliteContextFactory(services, connectionString, keepAlive: true);
        break;
      default:
        throw new InvalidOperationException(
          $"Unsupported {DatabaseOptions.SectionName}:Provider '{options.Provider}'. " +
          $"Supported: {DatabaseOptions.SqliteProvider}, {DatabaseOptions.SqliteInMemoryProvider}.");
    }

    services.AddScoped<IKarajobDbContextFactory, KarajobDbContextFactory>();
    services.AddSingleton(options);
    services.TryAddSingleton(TimeProvider.System);
    services.AddScoped<DatabaseInitializer>();
    services.AddScoped<DataPatchRunner>();
    services.AddScoped<IDatabaseTransfer, DatabaseTransferService>();
    return services;
  }

  public static IServiceCollection AddKarajobDailyBackup(
    this IServiceCollection services, DatabaseOptions databaseOptions, BackupOptions options)
  {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.KeepDaily, $"{BackupOptions.SectionName}:{nameof(BackupOptions.KeepDaily)}");
    // An in-memory database has nothing worth keeping across restarts.
    if (databaseOptions.Provider != DatabaseOptions.SqliteProvider) return services;

    services.AddSingleton(options);
    services.AddSingleton<DailyDatabaseBackup>();
    return services;
  }

  // Scoped so each context gets the ICurrentUser of its own scope (an HTTP request or a Blazor circuit).
  private static void AddSqliteContextFactory(IServiceCollection services, string connectionString, bool keepAlive)
  {
    services.AddDbContextFactory<KarajobDbContext>((serviceProvider, builder) =>
    {
      if (keepAlive)
      {
        serviceProvider.GetRequiredService<InMemoryDatabaseKeepAlive>();
      }

      builder.UseSqlite(connectionString, sqlite => sqlite.MigrationsAssembly(DatabaseOptions.SqliteMigrationsAssembly));
    }, ServiceLifetime.Scoped);
  }
}
