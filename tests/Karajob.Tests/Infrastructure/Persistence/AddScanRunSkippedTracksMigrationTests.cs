using Karajob.Infrastructure.Persistence;
using Karajob.Infrastructure.Users;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Karajob.Tests.Infrastructure.Persistence;

public class AddScanRunSkippedTracksMigrationTests : IAsyncLifetime
{
  private const string LastMigrationBeforeSkippedTracks = "20261226133032_AddRoleGroup";
  private const string RunId = "11111111-1111-1111-1111-111111111111";

  private SqliteConnection connection = null!;
  private KarajobDbContext context = null!;

  public async Task InitializeAsync()
  {
    connection = new SqliteConnection("DataSource=:memory:");
    await connection.OpenAsync();
    var options = new DbContextOptionsBuilder<KarajobDbContext>()
      .UseSqlite(connection, b => b.MigrationsAssembly(DatabaseOptions.SqliteMigrationsAssembly))
      .Options;
    context = new KarajobDbContext(options, new FixedCurrentUser(SeedData.OwnerId));

    await context.GetService<IMigrator>().MigrateAsync(LastMigrationBeforeSkippedTracks);
    await using (var command = connection.CreateCommand())
    {
      command.CommandText =
        $"""
        INSERT INTO ScanRuns (Id, UserId, Trigger, StartedAt, FinishedAt, BoardsScanned, PostingsFound, CardsAdded)
        VALUES (
          '{RunId}',
          (SELECT Id FROM Users LIMIT 1),
          0,
          '2026-11-01 00:00:00',
          '2026-11-01 00:01:00',
          4,
          30,
          2)
        """;
      await command.ExecuteNonQueryAsync();
    }

    await context.Database.MigrateAsync();
  }

  public async Task DisposeAsync()
  {
    await context.DisposeAsync();
    await connection.DisposeAsync();
  }

  [Fact]
  public async Task Migrate_ExistingRun_LoadsWithEmptySkippedTracks()
  {
    var run = await context.ScanRuns.IgnoreQueryFilters().SingleAsync();

    Assert.Empty(run.SkippedTracks);
  }

  [Fact]
  public async Task Migrate_ExistingRun_KeepsCounts()
  {
    var run = await context.ScanRuns.IgnoreQueryFilters().SingleAsync();

    Assert.Equal(Guid.Parse(RunId), run.Id);
    Assert.Equal((4, 30, 2), (run.BoardsScanned, run.PostingsFound, run.CardsAdded));
  }
}
