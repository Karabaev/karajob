using Karajob.Application.Scanning;
using Karajob.Domain.Vacancies;

namespace Karajob.Tests.Application.Scanning;

public class ScanServiceDedupTests : ScanFixture
{
  [Fact]
  public async Task RunAsync_DismissedPostingSameExternalId_IsNotReAdded()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    await AddDismissedVacancyAsync(OwnerId, "https://example.com/old-link", "gh-1");
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(VacancyStage.Dismissed, vacancy.Stage);
    Assert.Equal(0, (await LogFor(OwnerId).ListRecentAsync(1))[0].CardsAdded);
  }

  [Fact]
  public async Task RunAsync_DismissedVacancySameUrlOtherExternalId_IsNotReAdded()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    await AddDismissedVacancyAsync(OwnerId, "https://boards.greenhouse.io/acme/jobs/1");
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-new", "Unity Developer", url: "https://www.Boards.Greenhouse.io/acme/jobs/1/")]));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(VacancyStage.Dismissed, vacancy.Stage);
    Assert.Equal(0, (await LogFor(OwnerId).ListRecentAsync(1))[0].CardsAdded);
  }

  [Fact]
  public async Task RunAsync_PostingDismissedByOtherProfile_IsStillAddedForThisProfile()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    await AddDismissedVacancyAsync(SecondUserId, "https://example.com/old-link", "gh-1");
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(VacancyStage.Inbox, vacancy.Stage);
  }
}
