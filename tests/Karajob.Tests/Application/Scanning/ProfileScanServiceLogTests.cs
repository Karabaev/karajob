using Karajob.Application.Scanning;
using Karajob.Domain.Scanning;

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
}
