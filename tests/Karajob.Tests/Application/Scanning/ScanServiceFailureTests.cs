using Karajob.Application.Scanning;
using Karajob.Domain.Companies;

namespace Karajob.Tests.Application.Scanning;

public class ScanServiceFailureTests : ScanFixture
{
  [Fact]
  public async Task RunAsync_FailingBoard_IsRecordedAsErrorOnEachProfileRun()
  {
    await AddCompanyAsync("broken", "Broken Co", "broken", AtsProvider.Lever);
    await AddCompanyAsync("acme", "Acme", "acme");
    Lever.Returns("broken", AtsBoardResult.Failed(AtsFetchError.HttpError, "HTTP 500"));
    Greenhouse.Returns("acme", AtsBoardResult.Ok([]));

    await RunAsync();

    foreach (var userId in new[] { OwnerId, SecondUserId })
    {
      var run = Assert.Single(await LogFor(userId).ListRecentAsync(10));
      var error = Assert.Single(run.Errors);
      Assert.Equal("Broken Co", error.CompanyName);
      Assert.Equal(AtsProvider.Lever, error.Provider);
      Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }
  }

  [Fact]
  public async Task RunAsync_FailingBoard_OtherBoardsAreStillProcessed()
  {
    await AddCompanyAsync("broken", "Broken Co", "broken", AtsProvider.Lever);
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    Lever.Returns("broken", AtsBoardResult.Failed(AtsFetchError.Timeout, "timed out"));
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    Assert.Single(await LoadVacanciesAsync(OwnerId));
  }

  [Fact]
  public async Task RunAsync_FailingBoard_CountsBoardsScannedAndPostingsFromSuccessfulBoardsOnly()
  {
    await AddCompanyAsync("broken", "Broken Co", "broken", AtsProvider.Lever);
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    Lever.Returns("broken", AtsBoardResult.Failed(AtsFetchError.NotFound, "no such board"));
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer"), Posting("gh-2", "Accountant")]));

    await RunAsync();

    var run = Assert.Single(await LogFor(OwnerId).ListRecentAsync(10));
    Assert.Equal(2, run.BoardsScanned);
    Assert.Equal(2, run.PostingsFound);
    Assert.Equal(1, run.CardsAdded);
  }

  [Fact]
  public async Task RunAsync_ClientThrows_IsRecordedAsErrorAndOtherBoardsAreStillProcessed()
  {
    await AddCompanyAsync("broken", "Broken Co", "broken", AtsProvider.Lever);
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    Lever.Throws("broken");
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    var run = Assert.Single(await LogFor(OwnerId).ListRecentAsync(10));
    Assert.Equal("Broken Co", Assert.Single(run.Errors).CompanyName);
    Assert.Single(await LoadVacanciesAsync(OwnerId));
  }

  [Fact]
  public async Task IsDueAsync_NoRuns_IsDue()
  {
    Assert.True(await Service.IsDueAsync(TimeSpan.FromHours(6)));
  }

  [Fact]
  public async Task IsDueAsync_RecentRunOfAnyProfile_IsNotDueUntilIntervalPasses()
  {
    await RunAsync();

    Assert.False(await Service.IsDueAsync(TimeSpan.FromHours(6)));
    Assert.True(await Service.IsDueAsync(TimeSpan.Zero));
  }
}
