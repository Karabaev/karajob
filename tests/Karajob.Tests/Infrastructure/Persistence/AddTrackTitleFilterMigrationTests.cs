using Karajob.Infrastructure.Persistence;
using Karajob.Infrastructure.Users;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Karajob.Tests.Infrastructure.Persistence;

public class AddTrackTitleFilterMigrationTests : IAsyncLifetime
{
  private const string LastMigrationBeforeTitleFilter = "20261202093508_AddAtsBoards";
  private const string TrackId = "11111111-1111-1111-1111-111111111111";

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

    await context.GetService<IMigrator>().MigrateAsync(LastMigrationBeforeTitleFilter);
    await ExecuteAsync(
      $"""
      INSERT INTO Tracks (Id, UserId, Name, RoleId, Industries, WorkFormat, LanguageId, Status, CreatedAt)
      VALUES (
        '{TrackId}',
        (SELECT Id FROM Users LIMIT 1),
        'Legacy',
        (SELECT Id FROM Roles LIMIT 1),
        '[]',
        0,
        (SELECT Id FROM Languages LIMIT 1),
        0,
        '2026-11-01 00:00:00')
      """);
    await context.Database.MigrateAsync();
  }

  public async Task DisposeAsync()
  {
    await context.DisposeAsync();
    await connection.DisposeAsync();
  }

  [Fact]
  public async Task Migrate_ExistingTrack_LoadsWithEmptyTitleLists()
  {
    var track = await context.Tracks.SingleAsync(t => t.Name == "Legacy");

    Assert.Empty(track.TitleKeywords);
    Assert.Empty(track.TitleStopWords);
  }

  [Fact]
  public async Task Migrate_ExistingTrack_KeepsOtherColumns()
  {
    var track = await context.Tracks.SingleAsync(t => t.Name == "Legacy");

    Assert.Equal(Guid.Parse(TrackId), track.Id);
    Assert.Empty(track.Industries);
  }

  [Fact]
  public async Task Rollback_ToBeforeTitleFilter_DropsTitleColumnsAndKeepsTrack()
  {
    await context.GetService<IMigrator>().MigrateAsync(LastMigrationBeforeTitleFilter);

    var columns = await QueryStringsAsync("SELECT name FROM pragma_table_info('Tracks')");
    var tracks = await QueryStringsAsync("SELECT Name FROM Tracks");

    Assert.DoesNotContain("TitleKeywords", columns);
    Assert.DoesNotContain("TitleStopWords", columns);
    Assert.Equal(["Legacy"], tracks);
  }

  private async Task ExecuteAsync(string sql)
  {
    await using var command = connection.CreateCommand();
    command.CommandText = sql;
    await command.ExecuteNonQueryAsync();
  }

  private async Task<List<string>> QueryStringsAsync(string sql)
  {
    await using var command = connection.CreateCommand();
    command.CommandText = sql;
    await using var reader = await command.ExecuteReaderAsync();
    var result = new List<string>();
    while (await reader.ReadAsync())
    {
      result.Add(reader.GetValue(0).ToString()!);
    }

    return result;
  }
}
