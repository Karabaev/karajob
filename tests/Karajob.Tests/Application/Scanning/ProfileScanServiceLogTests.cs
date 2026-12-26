using Karajob.Application.Scanning;
using Karajob.Domain.Scanning;
using Karajob.Domain.Tracks;

namespace Karajob.Tests.Application.Scanning;

public class ProfileScanServiceLogTests : ScanFixture
{
  [Fact]
  public async Task ApplyAsync_MoreRunsThanRetention_KeepsOnlyNewest()
  {
    var total = ProfileScanService.LogRetention + 5;
    var service = ProfileScanFor(OwnerId);
    for (var i = 0; i < total; i++)
    {
      var startedAt = Now.AddMinutes(i);
      Clock.UtcNow = startedAt;
      await service.ApplyAsync(new ScanBatch(startedAt, [], []), ScanTrigger.Scheduled);
    }

    var runs = await LogFor(OwnerId).ListRecentAsync(total);

    Assert.Equal(ProfileScanService.LogRetention, runs.Count);
    Assert.Equal(Now.AddMinutes(total - 1), runs[0].StartedAt);
    Assert.Equal(Now.AddMinutes(total - ProfileScanService.LogRetention), runs[^1].StartedAt);
  }

  [Fact]
  public async Task ApplyAsync_PruningOneProfile_DoesNotTouchOtherProfileLog()
  {
    await ProfileScanFor(SecondUserId).ApplyAsync(new ScanBatch(Now, [], []), ScanTrigger.Scheduled);
    var service = ProfileScanFor(OwnerId);
    for (var i = 0; i < ProfileScanService.LogRetention + 2; i++)
    {
      var startedAt = Now.AddMinutes(i + 1);
      Clock.UtcNow = startedAt;
      await service.ApplyAsync(new ScanBatch(startedAt, [], []), ScanTrigger.Scheduled);
    }

    Assert.Single(await LogFor(SecondUserId).ListRecentAsync(100));
  }

  [Theory]
  [InlineData(TrackStatus.Active)]
  [InlineData(TrackStatus.Expanded)]
  public async Task RunAsync_ActiveTrackWithoutKeywords_IsLoggedAsSkippedAndGetsNoCard(TrackStatus status)
  {
    await AddBoardWithPostingAsync();
    await AddTrackAsync(OwnerId, [], status: status, name: "No keywords");

    await RunAsync();

    Assert.Equal(["No keywords"], await SkippedTracksFor(OwnerId));
    Assert.Empty(await LoadVacanciesAsync(OwnerId));
  }

  [Fact]
  public async Task RunAsync_SeveralTracksWithoutKeywords_LogsEveryName()
  {
    await AddTrackAsync(OwnerId, [], name: "First");
    await AddTrackAsync(OwnerId, [], name: "Second");

    await RunAsync();

    Assert.Equal(["First", "Second"], (await SkippedTracksFor(OwnerId)).Order());
  }

  [Theory]
  [InlineData(TrackStatus.Draft)]
  [InlineData(TrackStatus.Paused)]
  [InlineData(TrackStatus.Disabled)]
  public async Task RunAsync_InactiveTrackWithoutKeywords_IsNotLoggedAsSkipped(TrackStatus status)
  {
    await AddTrackAsync(OwnerId, [], status: status);

    await RunAsync();

    Assert.Empty(await SkippedTracksFor(OwnerId));
  }

  [Fact]
  public async Task RunAsync_TrackWithKeywords_IsNotLoggedAsSkipped()
  {
    await AddTrackAsync(OwnerId, ["Unity"]);

    await RunAsync();

    Assert.Empty(await SkippedTracksFor(OwnerId));
  }

  [Fact]
  public async Task RunAsync_TracksWithAndWithoutKeywords_SkipsOnlyTheLatter()
  {
    await AddBoardWithPostingAsync();
    var withKeywords = await AddTrackAsync(OwnerId, ["Unity"], name: "With keywords");
    await AddTrackAsync(OwnerId, [], name: "No keywords");

    await RunAsync();

    Assert.Equal(["No keywords"], await SkippedTracksFor(OwnerId));
    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(withKeywords, Assert.Single(vacancy.Matches).TrackId);
  }

  [Fact]
  public async Task RunAsync_OtherProfileSkippedTrack_IsNotInOwnLog()
  {
    await AddTrackAsync(OwnerId, [], name: "Mine");
    await AddTrackAsync(SecondUserId, [], name: "Theirs");

    await RunAsync();

    Assert.Equal(["Mine"], await SkippedTracksFor(OwnerId));
  }

  private async Task AddBoardWithPostingAsync()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));
  }

  private async Task<IReadOnlyList<string>> SkippedTracksFor(Guid userId)
  {
    var run = Assert.Single(await LogFor(userId).ListRecentAsync(10));
    return run.SkippedTracks;
  }
}
