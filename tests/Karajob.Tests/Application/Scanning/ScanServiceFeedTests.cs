using Karajob.Application.Scanning;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Scanning;

public class ScanServiceFeedTests : ScanFeedFixture
{
  private static readonly DateTime Published = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);

  [Fact]
  public async Task RunAsync_SeveralProfiles_ReadsEachFeedOnce()
  {
    await AddFeedBoardAsync();
    await AddJobBoardAsync("Other", "https://other.example.com", "https://other.example.com/rss");
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    await AddTrackAsync(SecondUserId, ["Gameplay"]);

    await RunAsync();

    Assert.Equal(new[] { "https://other.example.com/rss", FeedUrl }, Feeds.Calls.Order());
  }

  [Fact]
  public async Task RunAsync_BoardWithoutFeed_IsNotRead()
  {
    await AddFeedBoardAsync();
    await AddJobBoardAsync("LinkedIn", "https://linkedin.com");

    await RunAsync();

    Assert.Equal([FeedUrl], Feeds.Calls);
  }

  [Fact]
  public async Task RunAsync_MatchingEntryWithoutPage_CreatesInboxCardFromFeedData()
  {
    var boardId = await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"], roleId: SeedData.UnityDeveloperRoleId);
    FeedReturns(Entry(publishedAt: Published));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(VacancyStage.Inbox, vacancy.Stage);
    Assert.Equal(VacancySource.AiScan, vacancy.Source);
    Assert.Equal(boardId, vacancy.JobBoardId);
    Assert.Equal(JobUrl, vacancy.Url);
    Assert.Equal(FeedTitle, vacancy.Title);
    Assert.Equal("Feed description", vacancy.Description);
    Assert.Equal(Published, vacancy.PublishedAt);
    Assert.Equal(SeedData.UnityDeveloperRoleId, vacancy.RoleId);
    Assert.Null(vacancy.CompanyId);
    Assert.Null(vacancy.WorkFormat);
    Assert.Null(vacancy.ExternalPostingId);
    Assert.Null(vacancy.ExternalProvider);
  }

  [Fact]
  public async Task RunAsync_EntryMatchesTwoTracks_AddsScannerMatchPerTrackAndRoleOfFirst()
  {
    await AddFeedBoardAsync();
    var first = await AddTrackAsync(OwnerId, ["Gameplay"], roleId: SeedData.UnrealDeveloperRoleId, name: "First");
    // Both tracks share CreatedAt, so their order comes from the version 7 ids, which only differ across milliseconds.
    await Task.Delay(2);
    var second = await AddTrackAsync(OwnerId, ["Engineer"], roleId: SeedData.UnityDeveloperRoleId, name: "Second");
    FeedReturns(Entry());

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(new[] { first, second }.Order(), vacancy.Matches.Select(m => m.TrackId).Order());
    Assert.All(vacancy.Matches, m => Assert.Equal(MatchAuthor.Scanner, m.MatchedBy));
    Assert.Equal(SeedData.UnrealDeveloperRoleId, vacancy.RoleId);
  }

  [Fact]
  public async Task RunAsync_EntryMatchesNoActiveTrack_CreatesNothingAndDoesNotReadPage()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Unity"]);
    await AddTrackAsync(OwnerId, ["Gameplay"], status: TrackStatus.Disabled);
    await AddTrackAsync(OwnerId, []);
    FeedReturns(Entry());

    await RunAsync();

    Assert.Equal([FeedUrl], Feeds.Calls);
    Assert.Empty(Pages.Calls);
    Assert.Empty(await LoadVacanciesAsync(OwnerId));
  }

  [Fact]
  public async Task RunAsync_UrlAlreadyAmongDismissedVacancies_IsSkippedWithoutReadingPage()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    await AddDismissedVacancyAsync(OwnerId, JobUrl);
    FeedReturns(
      Entry(url: "http://www.remotegamejobs.com/jobs/gardens-gameplay-engineer-remote-job/?utm_source=rss"),
      Entry(url: JobUrl + "-new"));

    await RunAsync();

    Assert.Equal([JobUrl + "-new"], Pages.Calls);
    var added = Assert.Single(await LoadVacanciesAsync(OwnerId), v => v.Stage == VacancyStage.Inbox);
    Assert.Equal(JobUrl + "-new", added.Url);
  }

  [Fact]
  public async Task RunAsync_UrlWithTracking_ReadsPageWithRawUrlAndStoresNormalizedOne()
  {
    const string raw = "http://www.RemoteGameJobs.com/jobs/gardens-gameplay-engineer-remote-job/?utm_source=rss";
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry(url: raw));

    await RunAsync();

    Assert.Equal([raw], Pages.Calls);
    Assert.Equal(JobUrl, Assert.Single(await LoadVacanciesAsync(OwnerId)).Url);
  }

  [Fact]
  public async Task RunAsync_UnparsableUrl_SkipsOnlyThatEntry()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry(url: "not a url"), Entry());

    await RunAsync();

    Assert.Equal([JobUrl], Pages.Calls);
    Assert.Equal(JobUrl, Assert.Single(await LoadVacanciesAsync(OwnerId)).Url);
  }

  [Fact]
  public async Task RunAsync_PageHasData_CardTakesTitleDescriptionAndRemoteFromPage()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry(publishedAt: Published));
    Pages.Returns(JobUrl, Page(title: "  Senior Gameplay Engineer ", isRemote: true));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal("Senior Gameplay Engineer", vacancy.Title);
    Assert.Equal("Page description", vacancy.Description);
    Assert.Equal(WorkFormat.Remote, vacancy.WorkFormat);
    Assert.Equal(Published, vacancy.PublishedAt);
  }

  [Fact]
  public async Task RunAsync_PageWithoutTitleAndDescription_FallsBackToFeedValues()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry());
    Pages.Returns(JobUrl, Page(title: null, description: null));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(FeedTitle, vacancy.Title);
    Assert.Equal("Feed description", vacancy.Description);
    Assert.Null(vacancy.WorkFormat);
  }

  [Theory]
  [InlineData("Office Manager")]
  [InlineData("Gameplay Intern")]
  public async Task RunAsync_PageTitleDoesNotMatch_CreatesNoCard(string pageTitle)
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"], stopWords: ["Intern"]);
    FeedReturns(Entry());
    Pages.Returns(JobUrl, Page(title: pageTitle));

    await RunAsync();

    Assert.Equal([JobUrl], Pages.Calls);
    Assert.Empty(await LoadVacanciesAsync(OwnerId));
  }

  [Fact]
  public async Task RunAsync_PageTitleNarrowsMatches_MatchesAndRoleComeFromPageTitle()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gardens"], roleId: SeedData.UnrealDeveloperRoleId, name: "First");
    var second = await AddTrackAsync(OwnerId, ["Gameplay"], roleId: SeedData.UnityDeveloperRoleId, name: "Second");
    FeedReturns(Entry());
    Pages.Returns(JobUrl, Page(title: "Gameplay Engineer"));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(second, Assert.Single(vacancy.Matches).TrackId);
    Assert.Equal(SeedData.UnityDeveloperRoleId, vacancy.RoleId);
  }

  [Fact]
  public async Task RunAsync_PageTitleMatchesMoreTracks_AllAreMatched()
  {
    await AddFeedBoardAsync();
    var first = await AddTrackAsync(OwnerId, ["Gameplay"], name: "First");
    var second = await AddTrackAsync(OwnerId, ["Unity"], name: "Second");
    FeedReturns(Entry());
    Pages.Returns(JobUrl, Page(title: "Unity Gameplay Engineer"));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(new[] { first, second }.Order(), vacancy.Matches.Select(m => m.TrackId).Order());
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task RunAsync_TooLongTitle_IsTruncated(bool fromPage)
  {
    var longTitle = "Gameplay " + new string('x', Vacancy.TitleMaxLength);
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry(title: fromPage ? FeedTitle : longTitle));
    if (fromPage)
    {
      Pages.Returns(JobUrl, Page(title: longTitle));
    }

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(longTitle[..Vacancy.TitleMaxLength], vacancy.Title);
  }

  [Fact]
  public async Task RunAsync_SecondScan_AddsNothingAndDoesNotReadPageAgain()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry());
    Pages.Returns(JobUrl, Page());
    await RunAsync();
    Clock.UtcNow = Now.AddHours(1);

    await RunAsync();

    Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Single(await LoadCompaniesAsync());
    Assert.Single(Pages.Calls);
    var runs = await LogFor(OwnerId).ListRecentAsync(10);
    Assert.Equal([0, 1], runs.Select(r => r.CardsAdded));
  }

  [Fact]
  public async Task RunAsync_SameUrlTwiceAcrossFeeds_CreatesOneCard()
  {
    await AddFeedBoardAsync();
    await AddJobBoardAsync("Mirror", "https://mirror.example.com", "https://mirror.example.com/rss");
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry(), Entry(url: JobUrl + "/?utm_medium=feed"));
    Feeds.Returns("https://mirror.example.com/rss", JobFeedResult.Ok([Entry()]));

    await RunAsync();

    Assert.Single(await LoadVacanciesAsync(OwnerId));
  }

  [Fact]
  public async Task RunAsync_SameCompanyAndTitleWithDifferentUrls_CreatesTwoCardsForOneCompany()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry(), Entry(url: JobUrl + "-2"));
    Pages.Returns(JobUrl, Page());
    Pages.Returns(JobUrl + "-2", Page());

    await RunAsync();

    var vacancies = await LoadVacanciesAsync(OwnerId);
    Assert.Equal(2, vacancies.Count);
    var company = Assert.Single(await LoadCompaniesAsync());
    Assert.All(vacancies, v => Assert.Equal(company.Id, v.CompanyId));
  }
}
