using Karajob.Application.Scanning;
using Karajob.Domain.Scanning;
using Karajob.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Scanning;

public class ScanServiceProfilesTests : ScanFixture
{
  [Fact]
  public async Task RunAsync_TwoProfiles_EachGetsOnlyMatchesOfOwnTracks()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"], roleId: SeedData.UnityDeveloperRoleId);
    await AddTrackAsync(SecondUserId, ["Unreal"], roleId: SeedData.UnrealDeveloperRoleId);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer"), Posting("gh-2", "Unreal Engineer")]));

    await RunAsync();

    var owner = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal("gh-1", owner.ExternalPostingId);
    var second = Assert.Single(await LoadVacanciesAsync(SecondUserId));
    Assert.Equal("gh-2", second.ExternalPostingId);
    Assert.Equal(SeedData.UnrealDeveloperRoleId, second.RoleId);
  }

  [Fact]
  public async Task RunAsync_TwoProfiles_BoardIsFetchedOnce()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    await AddTrackAsync(SecondUserId, ["Unity"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    Assert.Equal(1, Greenhouse.CallCount("acme"));
    Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Single(await LoadVacanciesAsync(SecondUserId));
  }

  [Fact]
  public async Task RunAsync_TwoProfiles_EachSeesOnlyItsOwnRun()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    await AddTrackAsync(SecondUserId, ["Unreal"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync(ScanTrigger.Manual);

    var owner = Assert.Single(await LogFor(OwnerId).ListRecentAsync(10));
    var second = Assert.Single(await LogFor(SecondUserId).ListRecentAsync(10));
    Assert.NotEqual(owner.Id, second.Id);
    Assert.Equal(1, owner.CardsAdded);
    Assert.Equal(0, second.CardsAdded);
    Assert.Equal(ScanTrigger.Manual, owner.Trigger);
  }

  [Fact]
  public async Task RunAsync_ProfileWithoutTracks_StillLogsRun()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    var run = Assert.Single(await LogFor(SecondUserId).ListRecentAsync(10));
    Assert.Equal(1, run.BoardsScanned);
    Assert.Equal(1, run.PostingsFound);
    Assert.Equal(0, run.CardsAdded);
  }

  [Fact]
  public async Task RunAsync_LogsStartTimeAndTrigger()
  {
    await AddCompanyAsync("acme", "Acme", "acme");

    await RunAsync(ScanTrigger.Scheduled);

    var run = Assert.Single(await LogFor(OwnerId).ListRecentAsync(10));
    Assert.Equal(Now, run.StartedAt);
    Assert.Equal(ScanTrigger.Scheduled, run.Trigger);
    Assert.Empty(run.Errors);
  }
}
