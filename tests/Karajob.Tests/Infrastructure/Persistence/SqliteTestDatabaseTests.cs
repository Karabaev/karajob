using Karajob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Infrastructure.Persistence;

public class SqliteTestDatabaseTests
{
  [Fact]
  public async Task CreateAsync_NewDatabase_HasEveryMigrationApplied()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await using var context = database.CreateContext(SeedData.OwnerId);

    Assert.NotEmpty(await context.Database.GetAppliedMigrationsAsync());
    Assert.Empty(await context.Database.GetPendingMigrationsAsync());
  }

  [Fact]
  public async Task CreateAsync_NewDatabase_EnforcesForeignKeys()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await using var context = database.CreateContext(SeedData.OwnerId);

    var enabled = await context.Database.SqlQueryRaw<long>("PRAGMA foreign_keys").ToListAsync();

    Assert.Equal([1L], enabled);
  }

  [Fact]
  public async Task CreateAsync_ChangeInOneDatabase_IsNotVisibleInAnother()
  {
    await using var changed = await SqliteTestDatabase.CreateAsync();
    await using var untouched = await SqliteTestDatabase.CreateAsync();
    await using (var context = changed.CreateContext(SeedData.OwnerId))
    {
      await context.Users.ExecuteUpdateAsync(s => s.SetProperty(u => u.Name, "Changed"));
    }

    await using var later = await SqliteTestDatabase.CreateAsync();

    await using var untouchedContext = untouched.CreateContext(SeedData.OwnerId);
    await using var laterContext = later.CreateContext(SeedData.OwnerId);
    Assert.DoesNotContain(await untouchedContext.Users.ToListAsync(), u => u.Name == "Changed");
    Assert.DoesNotContain(await laterContext.Users.ToListAsync(), u => u.Name == "Changed");
  }
}
