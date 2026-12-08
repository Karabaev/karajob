using Karajob.Application.Common;
using Karajob.Application.JobBoards;
using Karajob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.JobBoards;

public class JobBoardServiceFeedTests : JobBoardServiceFixture
{
  private const string Feed = "https://remotegamejobs.com/rss";

  [Fact]
  public async Task CreateAsync_FeedUrl_IsNormalizedAndPersisted()
  {
    var item = await Service.CreateAsync(Input(feedUrl: "  HTTPS://RemoteGameJobs.com/rss "));

    Assert.Equal(Feed, item.FeedUrl);
    await using var context = Database.CreateContext(SeedData.OwnerId);
    Assert.Equal(Feed, (await context.JobBoards.SingleAsync()).FeedUrl);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task CreateAsync_BlankFeedUrl_IsStoredAsNull(string? feedUrl)
  {
    var item = await Service.CreateAsync(Input(feedUrl: feedUrl));

    Assert.Null(item.FeedUrl);
  }

  [Fact]
  public async Task ListAndFindAsync_BoardWithFeed_ReturnFeedUrl()
  {
    var created = await Service.CreateAsync(Input(feedUrl: Feed));

    Assert.Equal(Feed, Assert.Single(await Service.ListAsync(null)).FeedUrl);
    Assert.Equal(Feed, (await Service.FindAsync(created.Id))!.FeedUrl);
  }

  [Theory]
  [InlineData("not a url")]
  [InlineData("/rss")]
  [InlineData("ftp://remotegamejobs.com/rss")]
  public async Task CreateAsync_InvalidFeedUrl_ThrowsValidationErrorOnFeedUrlAndPersistsNothing(string feedUrl)
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.CreateAsync(Input(feedUrl: feedUrl)));

    Assert.Contains(nameof(JobBoardInput.FeedUrl), exception.Errors.Keys);
    Assert.Empty(await Service.ListAsync(null));
  }

  [Fact]
  public async Task UpdateAsync_FeedUrl_IsPersisted()
  {
    var created = await Service.CreateAsync(Input());

    var updated = await Service.UpdateAsync(created.Id, Input(feedUrl: Feed));

    Assert.Equal(Feed, updated.FeedUrl);
    Assert.Equal(Feed, (await Service.FindAsync(created.Id))!.FeedUrl);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("  ")]
  public async Task UpdateAsync_BlankFeedUrl_ClearsIt(string? blank)
  {
    var created = await Service.CreateAsync(Input(feedUrl: Feed));
    Assert.Equal(Feed, created.FeedUrl);

    var updated = await Service.UpdateAsync(created.Id, Input(feedUrl: blank));

    Assert.Null(updated.FeedUrl);
    Assert.Null((await Service.FindAsync(created.Id))!.FeedUrl);
  }

  [Fact]
  public async Task UpdateAsync_InvalidFeedUrl_ThrowsValidationErrorOnFeedUrl()
  {
    var created = await Service.CreateAsync(Input());

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateAsync(created.Id, Input(feedUrl: "nonsense")));

    Assert.Contains(nameof(JobBoardInput.FeedUrl), exception.Errors.Keys);
  }

  [Fact]
  public async Task UpdateAsync_OwnUnchangedFeedUrl_Succeeds()
  {
    var created = await Service.CreateAsync(Input(feedUrl: Feed));

    var updated = await Service.UpdateAsync(created.Id, Input(description: "new", feedUrl: Feed));

    Assert.Equal(Feed, updated.FeedUrl);
  }

  [Fact]
  public async Task CreateAsync_FeedUrlTakenByAnotherBoard_ThrowsValidationErrorOnFeedUrl()
  {
    await Service.CreateAsync(Input("First", "https://first.example.com", feedUrl: Feed));

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(Input("Second", "https://second.example.com", feedUrl: "HTTPS://RemoteGameJobs.com/rss")));

    Assert.Contains(nameof(JobBoardInput.FeedUrl), exception.Errors.Keys);
  }

  [Fact]
  public async Task UpdateAsync_FeedUrlTakenByAnotherBoard_ThrowsValidationErrorOnFeedUrl()
  {
    await Service.CreateAsync(Input("First", "https://first.example.com", feedUrl: Feed));
    var second = await Service.CreateAsync(Input("Second", "https://second.example.com"));

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateAsync(second.Id, Input("Second", "https://second.example.com", feedUrl: Feed)));

    Assert.Contains(nameof(JobBoardInput.FeedUrl), exception.Errors.Keys);
  }

  [Fact]
  public async Task CreateAsync_SeveralBoardsWithoutFeed_AreAllowed()
  {
    await Service.CreateAsync(Input("First", "https://first.example.com"));

    await Service.CreateAsync(Input("Second", "https://second.example.com"));

    Assert.Equal(2, (await Service.ListAsync(null)).Count);
  }
}
