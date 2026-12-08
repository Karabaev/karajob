namespace Karajob.Tests.Application.Scanning;

public class ScanServiceFeedPageFailureTests : ScanFeedFixture
{
  [Fact]
  public async Task RunAsync_ThrowingPageReader_StillCreatesTheCardFromTheFeed()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry());
    Pages.Throws(JobUrl);

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(FeedTitle, vacancy.Title);
    Assert.Equal("Feed description", vacancy.Description);
    Assert.Null(vacancy.CompanyId);
  }
}
