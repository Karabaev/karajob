using Karajob.Infrastructure.Persistence;
using Karajob.Infrastructure.Users;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Infrastructure.Persistence;

public class SqliteTestDatabase : IAsyncDisposable
{
  // Applying every migration takes most of a second, so it runs once and each test gets a copy of the result.
  private static readonly Lazy<Task<SqliteTestDatabase>> template = new(CreateMigratedAsync);

  private readonly SqliteConnection connection;
  private readonly DbContextOptions<KarajobDbContext> options;

  public static async Task<SqliteTestDatabase> CreateAsync()
  {
    var source = await template.Value;
    var database = new SqliteTestDatabase();
    // SqliteConnection is not thread-safe and test classes run in parallel.
    lock (source.connection)
    {
      source.connection.BackupDatabase(database.connection);
    }

    return database;
  }

  public KarajobDbContext CreateContext(Guid userId)
  {
    return new KarajobDbContext(options, new FixedCurrentUser(userId));
  }

  public async ValueTask DisposeAsync()
  {
    await connection.DisposeAsync();
  }

  private static async Task<SqliteTestDatabase> CreateMigratedAsync()
  {
    var database = new SqliteTestDatabase();
    await using var context = database.CreateContext(SeedData.OwnerId);
    await context.Database.MigrateAsync();
    return database;
  }

  private SqliteTestDatabase()
  {
    connection = new SqliteConnection("DataSource=:memory:");
    connection.Open();
    options = new DbContextOptionsBuilder<KarajobDbContext>()
      .UseSqlite(connection, b => b.MigrationsAssembly(DatabaseOptions.SqliteMigrationsAssembly))
      .Options;
  }
}
