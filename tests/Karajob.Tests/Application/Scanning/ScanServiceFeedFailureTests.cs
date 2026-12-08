using Karajob.Application.Scanning;

namespace Karajob.Tests.Application.Scanning;

public class ScanServiceFeedFailureTests : ScanFeedFixture
{
  private const string BrokenFeed = "https://broken.example.com/rss";

  [Fact]
  public async Task RunAsync_FailingFeed_IsRecordedAsErrorOnEachProfileRun()
  {
    await AddBrokenBoardAsync();
    Feeds.Returns(BrokenFeed, JobFeedResult.Failed(AtsFetchError.HttpError, "HTTP 500"));

    await RunAsync();

    foreach (var userId in new[] { OwnerId, SecondUserId })
    {
      var run = Assert.Single(await LogFor(userId).ListRecentAsync(10));
      var error = Assert.Single(run.Errors);
      Assert.Equal("Broken Board", error.CompanyName);
      Assert.Null(error.Provider);
      Assert.Contains(nameof(AtsFetchError.HttpError), error.Message);
      Assert.Contains("HTTP 500", error.Message);
    }
  }

  [Fact]
  public async Task RunAsync_ThrowingFeedReader_IsRecordedAsError()
  {
    await AddBrokenBoardAsync();
    Feeds.Throws(BrokenFeed);

    await RunAsync();

    var run = Assert.Single(await LogFor(OwnerId).ListRecentAsync(10));
    var error = Assert.Single(run.Errors);
    Assert.Equal("Broken Board", error.CompanyName);
    Assert.Null(error.Provider);
    Assert.Contains("reader bug", error.Message);
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task RunAsync_BrokenFeed_OtherFeedsAtsBoardsAndProfilesAreStillProcessed(bool throws)
  {
    await AddBrokenBoardAsync();
    await AddFeedBoardAsync();
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    await AddTrackAsync(SecondUserId, ["Gameplay"]);
    if (throws)
    {
      Feeds.Throws(BrokenFeed);
    }
    else
    {
      Feeds.Returns(BrokenFeed, JobFeedResult.Failed(AtsFetchError.Timeout, "timed out"));
    }

    FeedReturns(Entry());
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Gameplay Programmer")]));

    await RunAsync();

    Assert.Equal(2, (await LoadVacanciesAsync(OwnerId)).Count);
    Assert.Equal(2, (await LoadVacanciesAsync(SecondUserId)).Count);
  }

  [Fact]
  public async Task RunAsync_AtsBoardsAndFeeds_AreCountedTogether()
  {
    await AddBrokenBoardAsync();
    await AddFeedBoardAsync();
    await AddJobBoardAsync("LinkedIn", "https://linkedin.com");
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    Feeds.Returns(BrokenFeed, JobFeedResult.Failed(AtsFetchError.NotFound, "HTTP 404"));
    FeedReturns(Entry(), Entry(title: "Accountant", url: JobUrl + "-2"));
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Gameplay Programmer")]));

    await RunAsync();

    var run = Assert.Single(await LogFor(OwnerId).ListRecentAsync(10));
    Assert.Equal(3, run.BoardsScanned);
    Assert.Equal(3, run.PostingsFound);
    Assert.Equal(2, run.CardsAdded);
  }

  private Task<Guid> AddBrokenBoardAsync()
  {
    return AddJobBoardAsync("Broken Board", "https://broken.example.com", BrokenFeed);
  }
}
