using Karajob.Application.JobBoards;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Application.Vacancies;
using Karajob.Tests.Infrastructure.Persistence;

namespace Karajob.Tests.Application.JobBoards;

public abstract class JobBoardServiceFixture : IAsyncLifetime
{
  protected SqliteTestDatabase Database { get; private set; } = null!;
  protected JobBoardService Service { get; private set; } = null!;
  internal StubPageTitleReader TitleReader { get; } = new();

  protected static JobBoardInput Input(
    string name = "LinkedIn",
    string url = "https://www.linkedin.com/jobs",
    string? description = null,
    string? feedUrl = null,
    bool requiresPaidSubscription = false)
  {
    return new JobBoardInput(name, url, description, feedUrl, requiresPaidSubscription);
  }

  protected JobBoardService ServiceFor(Guid userId)
  {
    return TestDbContextFactory.CreateJobBoardService(Database, userId, TitleReader);
  }

  public async Task InitializeAsync()
  {
    Database = await SqliteTestDatabase.CreateAsync();
    Service = ServiceFor(SeedData.OwnerId);
  }

  public async Task DisposeAsync()
  {
    await Database.DisposeAsync();
  }
}
