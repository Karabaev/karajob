using Karajob.Domain.JobBoards;
using Karajob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Infrastructure.Persistence;

public class JobBoardPersistenceTests
{
  [Fact]
  public async Task SaveChanges_JobBoard_RoundTripsAllFields()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    var board = new JobBoard("Head Hunter", "https://hh.ru") { Description = "RU board" };
    await using (var context = database.CreateContext(SeedData.OwnerId))
    {
      context.JobBoards.Add(board);
      await context.SaveChangesAsync();
    }

    await using var read = database.CreateContext(SeedData.OwnerId);
    var loaded = await read.JobBoards.SingleAsync(b => b.Id == board.Id);
    Assert.Equal("Head Hunter", loaded.Name);
    Assert.Equal("head hunter", loaded.NormalizedName);
    Assert.Equal("https://hh.ru", loaded.Url);
    Assert.Equal("RU board", loaded.Description);
  }

  [Fact]
  public async Task SaveChanges_DuplicateNormalizedName_ThrowsDbUpdateException()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await PersistenceFixtures.AddJobBoardAsync(database, "LinkedIn", "https://linkedin.com");
    await using var context = database.CreateContext(SeedData.OwnerId);
    context.JobBoards.Add(new JobBoard("  LINKEDIN ", "https://other.example.com"));

    await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
  }

  [Fact]
  public async Task SaveChanges_DuplicateUrl_ThrowsDbUpdateException()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await PersistenceFixtures.AddJobBoardAsync(database, "LinkedIn", "https://linkedin.com");
    await using var context = database.CreateContext(SeedData.OwnerId);
    context.JobBoards.Add(new JobBoard("Other", "HTTPS://LINKEDIN.COM"));

    await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
  }

  [Fact]
  public async Task SaveChanges_DeletingJobBoardReferencedByVacancy_ThrowsDbUpdateException()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    var board = await PersistenceFixtures.AddJobBoardAsync(database);
    await PersistenceFixtures.AddVacancyWithJobBoardAsync(database, SeedData.OwnerId, board.Id);
    await using var context = database.CreateContext(SeedData.OwnerId);
    var loaded = await context.JobBoards.SingleAsync(b => b.Id == board.Id);

    context.JobBoards.Remove(loaded);

    await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
  }

  [Fact]
  public async Task SaveChanges_VacancyWithUnknownJobBoard_ThrowsDbUpdateException()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();

    await Assert.ThrowsAsync<DbUpdateException>(
      () => PersistenceFixtures.AddVacancyWithJobBoardAsync(database, SeedData.OwnerId, Guid.NewGuid()));
  }

  [Fact]
  public async Task SaveChanges_DeletingJobBoardWithoutVacancies_Succeeds()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    var board = await PersistenceFixtures.AddJobBoardAsync(database);
    await using var context = database.CreateContext(SeedData.OwnerId);
    context.JobBoards.Remove(await context.JobBoards.SingleAsync(b => b.Id == board.Id));

    await context.SaveChangesAsync();

    Assert.False(await context.JobBoards.AnyAsync());
  }

  [Fact]
  public async Task Vacancy_SavedWithJobBoard_RoundTripsJobBoardId()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    var board = await PersistenceFixtures.AddJobBoardAsync(database);
    var vacancy = await PersistenceFixtures.AddVacancyWithJobBoardAsync(database, SeedData.OwnerId, board.Id);

    await using var context = database.CreateContext(SeedData.OwnerId);
    Assert.Equal(board.Id, (await context.Vacancies.SingleAsync(v => v.Id == vacancy.Id)).JobBoardId);
  }

  [Fact]
  public async Task JobBoards_Saved_AreVisibleToAllUsers()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    var other = await PersistenceFixtures.AddUserAsync(database);
    var board = await PersistenceFixtures.AddJobBoardAsync(database);

    await using var owner = database.CreateContext(SeedData.OwnerId);
    await using var otherContext = database.CreateContext(other.Id);

    Assert.True(await owner.JobBoards.AnyAsync(b => b.Id == board.Id));
    Assert.True(await otherContext.JobBoards.AnyAsync(b => b.Id == board.Id));
  }

  [Fact]
  public async Task Model_JobBoard_IsMappedWithoutQueryFilter()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await using var context = database.CreateContext(SeedData.OwnerId);

    var entityType = context.Model.FindEntityType(typeof(JobBoard));

    Assert.NotNull(entityType);
    Assert.Empty(entityType.GetDeclaredQueryFilters());
  }

  [Fact]
  public async Task Migrate_Fresh_SeedsNoJobBoards()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await using var context = database.CreateContext(SeedData.OwnerId);

    Assert.False(await context.JobBoards.AnyAsync());
  }
}
