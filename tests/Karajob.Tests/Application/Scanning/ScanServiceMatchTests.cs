using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Scanning;

public class ScanServiceMatchTests : ScanFixture
{
  private static readonly DateTime Published = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);

  [Fact]
  public async Task RunAsync_MatchingTitle_CreatesInboxVacancyWithPostingData()
  {
    var companyId = await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"], roleId: SeedData.UnityDeveloperRoleId);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Senior Unity Developer", description: "Markdown body", publishedAt: Published)]));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(VacancySource.AiScan, vacancy.Source);
    Assert.Equal(VacancyStage.Inbox, vacancy.Stage);
    Assert.Equal(AtsProvider.Greenhouse, vacancy.ExternalProvider);
    Assert.Equal("gh-1", vacancy.ExternalPostingId);
    Assert.Equal("Senior Unity Developer", vacancy.Title);
    Assert.Equal("https://boards.greenhouse.io/acme/jobs/gh-1", vacancy.Url);
    Assert.Equal(companyId, vacancy.CompanyId);
    Assert.Equal("Markdown body", vacancy.Description);
    Assert.Equal(Published, vacancy.PublishedAt);
    Assert.Equal(SeedData.UnityDeveloperRoleId, vacancy.RoleId);
  }

  [Fact]
  public async Task RunAsync_MatchingTitle_AddsScannerMatchWithoutScore()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    var trackId = await AddTrackAsync(OwnerId, ["Unity"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    var match = Assert.Single(vacancy.Matches);
    Assert.Equal(trackId, match.TrackId);
    Assert.Equal(MatchAuthor.Scanner, match.MatchedBy);
    Assert.Null(match.Score);
  }

  [Fact]
  public async Task RunAsync_PostingMatchesTwoTracks_CreatesOneVacancyWithTwoMatches()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    var first = await AddTrackAsync(OwnerId, ["Unity"], name: "First");
    var second = await AddTrackAsync(OwnerId, ["Developer"], name: "Second");
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(new[] { first, second }.Order(), vacancy.Matches.Select(m => m.TrackId).Order());
  }

  [Fact]
  public async Task RunAsync_TitleMatchesNoTrack_CreatesNothing()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Accountant")]));

    await RunAsync();

    Assert.Empty(await LoadVacanciesAsync(OwnerId));
  }

  [Fact]
  public async Task RunAsync_RepeatedScan_AddsNothingAndLogsZeroCards()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));
    await RunAsync();
    Clock.UtcNow = Now.AddHours(1);

    await RunAsync();

    Assert.Single(await LoadVacanciesAsync(OwnerId));
    var runs = await LogFor(OwnerId).ListRecentAsync(10);
    Assert.Equal([0, 1], runs.Select(r => r.CardsAdded));
  }

  [Fact]
  public async Task RunAsync_NewPostingAfterEarlierScan_AddsOnlyTheNewOne()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));
    await RunAsync();
    Clock.UtcNow = Now.AddHours(1);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer"), Posting("gh-2", "Unity Engineer")]));

    await RunAsync();

    Assert.Equal(2, (await LoadVacanciesAsync(OwnerId)).Count);
    Assert.Equal(1, (await LogFor(OwnerId).ListRecentAsync(1))[0].CardsAdded);
  }

  [Theory]
  [InlineData(TrackStatus.Draft)]
  [InlineData(TrackStatus.Disabled)]
  public async Task RunAsync_TrackNotActive_IsIgnored(TrackStatus status)
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"], status: status);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    Assert.Empty(await LoadVacanciesAsync(OwnerId));
  }

  [Fact]
  public async Task RunAsync_ActiveTrackWithoutKeywords_IsIgnored()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, []);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    Assert.Empty(await LoadVacanciesAsync(OwnerId));
  }

  [Fact]
  public async Task RunAsync_TitleHitsStopWord_ExcludesPosting()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"], stopWords: ["Intern"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Intern"), Posting("gh-2", "Unity Developer")]));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal("gh-2", vacancy.ExternalPostingId);
  }

  [Fact]
  public async Task RunAsync_CompanyWithoutAtsBoard_IsNotFetched()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddCompanyAsync("plain", "Plain");
    await AddTrackAsync(OwnerId, ["Unity"]);

    await RunAsync();

    Assert.Equal(["acme"], Greenhouse.Calls);
  }
}
