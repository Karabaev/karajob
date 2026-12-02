using Karajob.Domain.Companies;

namespace Karajob.Tests.Infrastructure.Scanning;

public class AshbyClientTests
{
  private static readonly AtsBoard Board = new(AtsProvider.Ashby, "linear");

  private static string Job(bool isRemote, string workplaceType)
  {
    return $$"""
      {"jobs":[{"id":"j1","title":"T","jobUrl":"https://jobs.ashbyhq.com/linear/j1","location":"Berlin","isRemote":{{isRemote.ToString().ToLowerInvariant()}},
      "workplaceType":"{{workplaceType}}","isListed":true,"publishedAt":"2026-10-21T23:20:54.426+00:00","descriptionHtml":"<p>d</p>"}]}
      """;
  }

  [Fact]
  public async Task FetchPostingsAsync_Board_RequestsPostingApiWithCompensation()
  {
    var handler = FakeAtsHandler.Json(AtsFixtures.Read(AtsFixtures.AshbyFile));

    await AtsFixtures.Ashby(handler).FetchPostingsAsync(Board);

    Assert.Equal(["https://api.ashbyhq.com/posting-api/job-board/linear?includeCompensation=true"], handler.Requests);
  }

  [Fact]
  public async Task FetchPostingsAsync_UnlistedJob_IsSkipped()
  {
    var result = await AtsFixtures.Ashby(AtsFixtures.HandlerFor(AtsProvider.Ashby)).FetchPostingsAsync(Board);

    Assert.Equal(
      ["f16dd5e9-ed10-4b8e-b5d7-1b8b5e3f002f", "c97e034e-19a8-4ec7-89a5-c81987451da8"],
      result.Postings.Select(p => p.ExternalId));
  }

  [Fact]
  public async Task FetchPostingsAsync_Fixture_MapsTitleUrlLocationAndRemote()
  {
    var result = await AtsFixtures.Ashby(AtsFixtures.HandlerFor(AtsProvider.Ashby)).FetchPostingsAsync(Board);

    var first = result.Postings[0];
    Assert.Equal("Creative Producer", first.Title);
    Assert.Equal("https://jobs.ashbyhq.com/linear/f16dd5e9-ed10-4b8e-b5d7-1b8b5e3f002f", first.Url);
    Assert.Equal("North America", first.Location);
    Assert.True(first.IsRemote);
  }

  [Fact]
  public async Task FetchPostingsAsync_WorkplaceTypeRemoteWithoutIsRemote_IsRemote()
  {
    var result = await AtsFixtures.Ashby(FakeAtsHandler.Json(Job(false, "Remote"))).FetchPostingsAsync(Board);

    Assert.True(Assert.Single(result.Postings).IsRemote);
  }

  [Fact]
  public async Task FetchPostingsAsync_HybridNotRemote_IsNotRemote()
  {
    var result = await AtsFixtures.Ashby(FakeAtsHandler.Json(Job(false, "Hybrid"))).FetchPostingsAsync(Board);

    Assert.False(Assert.Single(result.Postings).IsRemote);
  }

  [Fact]
  public async Task FetchPostingsAsync_DescriptionHtml_BecomesMarkdown()
  {
    var result = await AtsFixtures.Ashby(AtsFixtures.HandlerFor(AtsProvider.Ashby)).FetchPostingsAsync(Board);

    Assert.Contains("At Linear, we", result.Postings[0].Description);
  }

  [Fact]
  public async Task FetchPostingsAsync_PublishedAt_IsUtc()
  {
    var result = await AtsFixtures.Ashby(AtsFixtures.HandlerFor(AtsProvider.Ashby)).FetchPostingsAsync(Board);

    Assert.Equal(new DateTime(2026, 10, 21, 23, 20, 54, 426, DateTimeKind.Utc), result.Postings[0].PublishedAt);
  }
}
