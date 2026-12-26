using Karajob.Domain.Companies;
using Karajob.Domain.Scanning;

namespace Karajob.Tests.Application.Scanning;

public class ScanLogServiceTests : ScanFixture
{
  [Fact]
  public async Task ListRecentAsync_ReturnsNewestFirst()
  {
    await SeedRunsAsync(OwnerId, 3);

    var runs = await LogFor(OwnerId).ListRecentAsync(10);

    Assert.Equal([Now.AddHours(2), Now.AddHours(1), Now], runs.Select(r => r.StartedAt));
  }

  [Fact]
  public async Task ListRecentAsync_CountLimitsToNewest()
  {
    await SeedRunsAsync(OwnerId, 5);

    var runs = await LogFor(OwnerId).ListRecentAsync(2);

    Assert.Equal([Now.AddHours(4), Now.AddHours(3)], runs.Select(r => r.StartedAt));
  }

  [Fact]
  public async Task ListRecentAsync_IncludesErrorsAndCounts()
  {
    await using (var context = Database.CreateContext(OwnerId))
    {
      var run = new ScanRun(OwnerId, ScanTrigger.Manual, Now, Now.AddMinutes(1), 4, 30, 2);
      run.AddError("Broken Co", AtsProvider.Lever, "HTTP 500");
      context.ScanRuns.Add(run);
      await context.SaveChangesAsync();
    }

    var item = Assert.Single(await LogFor(OwnerId).ListRecentAsync(10));

    Assert.Equal(ScanTrigger.Manual, item.Trigger);
    Assert.Equal(Now, item.StartedAt);
    Assert.Equal(Now.AddMinutes(1), item.FinishedAt);
    Assert.Equal((4, 30, 2), (item.BoardsScanned, item.PostingsFound, item.CardsAdded));
    var error = Assert.Single(item.Errors);
    Assert.Equal(("Broken Co", AtsProvider.Lever, "HTTP 500"), (error.CompanyName, error.Provider, error.Message));
  }

  [Fact]
  public async Task ListRecentAsync_ReturnsSkippedTracks()
  {
    await using (var context = Database.CreateContext(OwnerId))
    {
      var run = new ScanRun(OwnerId, ScanTrigger.Scheduled, Now, Now.AddMinutes(1), 0, 0, 0);
      run.SkippedTracks.Add("Unity EU");
      run.SkippedTracks.Add("Backend");
      context.ScanRuns.Add(run);
      await context.SaveChangesAsync();
    }

    var item = Assert.Single(await LogFor(OwnerId).ListRecentAsync(10));

    Assert.Equal(["Unity EU", "Backend"], item.SkippedTracks);
  }

  [Fact]
  public async Task ListRecentAsync_FeedError_HasNullProvider()
  {
    await using (var context = Database.CreateContext(OwnerId))
    {
      var run = new ScanRun(OwnerId, ScanTrigger.Scheduled, Now, Now.AddMinutes(1), 1, 0, 0);
      run.AddError("Remote Game Jobs", null, "HTTP 500");
      context.ScanRuns.Add(run);
      await context.SaveChangesAsync();
    }

    var item = Assert.Single(await LogFor(OwnerId).ListRecentAsync(10));

    var error = Assert.Single(item.Errors);
    Assert.Equal("Remote Game Jobs", error.CompanyName);
    Assert.Null(error.Provider);
  }

  [Fact]
  public async Task ListRecentAsync_OtherProfileRuns_AreNotReturned()
  {
    await SeedRunsAsync(SecondUserId, 2);

    var runs = await LogFor(OwnerId).ListRecentAsync(10);

    Assert.Empty(runs);
  }

  private async Task SeedRunsAsync(Guid userId, int count)
  {
    await using var context = Database.CreateContext(userId);
    for (var i = 0; i < count; i++)
    {
      var startedAt = Now.AddHours(i);
      context.ScanRuns.Add(new ScanRun(userId, ScanTrigger.Scheduled, startedAt, startedAt.AddMinutes(1), 1, 1, 0));
    }

    await context.SaveChangesAsync();
  }
}
