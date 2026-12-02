using Karajob.Domain.Companies;

namespace Karajob.Tests.Infrastructure.Scanning;

public class GreenhouseClientTests
{
  private static readonly AtsBoard Board = new(AtsProvider.Greenhouse, "gitlab");

  [Fact]
  public async Task FetchPostingsAsync_Board_RequestsGlobalBoardsApiWithContent()
  {
    var handler = FakeAtsHandler.Json(AtsFixtures.Read(AtsFixtures.GreenhouseFile));

    await AtsFixtures.Greenhouse(handler).FetchPostingsAsync(Board);

    Assert.Equal(["https://boards-api.greenhouse.io/v1/boards/gitlab/jobs?content=true"], handler.Requests);
  }

  [Fact]
  public async Task FetchPostingsAsync_Fixture_ReturnsAllJobs()
  {
    var result = await AtsFixtures.Greenhouse(AtsFixtures.HandlerFor(AtsProvider.Greenhouse)).FetchPostingsAsync(Board);

    Assert.True(result.IsSuccess);
    Assert.Equal(["8962191002", "8636648002", "8827370002"], result.Postings.Select(p => p.ExternalId));
  }

  [Fact]
  public async Task FetchPostingsAsync_Fixture_MapsTitleUrlAndLocation()
  {
    var result = await AtsFixtures.Greenhouse(AtsFixtures.HandlerFor(AtsProvider.Greenhouse)).FetchPostingsAsync(Board);

    var first = result.Postings[0];
    Assert.Equal("Backend Engineer (Go), Primitives: Workflow Engine", first.Title);
    Assert.Equal("https://job-boards.greenhouse.io/gitlab/jobs/8962191002", first.Url);
    Assert.Equal("Remote, United Kingdom", first.Location);
  }

  [Fact]
  public async Task FetchPostingsAsync_TitleWithLeadingSpace_IsTrimmed()
  {
    var result = await AtsFixtures.Greenhouse(AtsFixtures.HandlerFor(AtsProvider.Greenhouse)).FetchPostingsAsync(Board);

    Assert.Equal("Engineering Manager, Dedicated Integrations", result.Postings[1].Title);
  }

  [Fact]
  public async Task FetchPostingsAsync_Fixture_IsRemoteFollowsLocationName()
  {
    var result = await AtsFixtures.Greenhouse(AtsFixtures.HandlerFor(AtsProvider.Greenhouse)).FetchPostingsAsync(Board);

    Assert.Equal([true, true, false], result.Postings.Select(p => p.IsRemote));
  }

  [Fact]
  public async Task FetchPostingsAsync_EscapedHtmlContent_IsDecodedIntoMarkdown()
  {
    var result = await AtsFixtures.Greenhouse(AtsFixtures.HandlerFor(AtsProvider.Greenhouse)).FetchPostingsAsync(Board);

    Assert.Contains("GitLab is the intelligent orchestration platform for DevSecOps", result.Postings[0].Description);
  }

  [Fact]
  public async Task FetchPostingsAsync_FirstPublished_IsConvertedToUtc()
  {
    var result = await AtsFixtures.Greenhouse(AtsFixtures.HandlerFor(AtsProvider.Greenhouse)).FetchPostingsAsync(Board);

    Assert.Equal(new DateTime(2026, 12, 1, 9, 32, 27, DateTimeKind.Utc), result.Postings[0].PublishedAt);
  }

  [Fact]
  public async Task FetchPostingsAsync_NoFirstPublished_FallsBackToUpdatedAt()
  {
    var json = """
      {"jobs":[{"id":1,"title":"T","absolute_url":"https://x.example/1","location":{"name":"Berlin"},
      "first_published":null,"updated_at":"2026-01-02T03:04:05-05:00","content":"&lt;p&gt;x&lt;/p&gt;"}]}
      """;

    var result = await AtsFixtures.Greenhouse(FakeAtsHandler.Json(json)).FetchPostingsAsync(Board);

    var posting = Assert.Single(result.Postings);
    Assert.Equal(new DateTime(2026, 1, 2, 8, 4, 5, DateTimeKind.Utc), posting.PublishedAt);
  }

  [Fact]
  public async Task FetchPostingsAsync_JobsWithoutTitleOrUrl_AreSkippedAndValuesTrimmed()
  {
    var json = """
      {"jobs":[
      {"id":1,"title":"  ","absolute_url":"https://x.example/1","location":{"name":"A"},"first_published":null,"updated_at":"2026-01-02T03:04:05Z","content":""},
      {"id":2,"title":"No url","absolute_url":" ","location":{"name":"A"},"first_published":null,"updated_at":"2026-01-02T03:04:05Z","content":""},
      {"id":3,"title":"  Kept  ","absolute_url":" https://x.example/3 ","location":{"name":"A"},"first_published":null,"updated_at":"2026-01-02T03:04:05Z","content":""}]}
      """;

    var result = await AtsFixtures.Greenhouse(FakeAtsHandler.Json(json)).FetchPostingsAsync(Board);

    var posting = Assert.Single(result.Postings);
    Assert.Equal("3", posting.ExternalId);
    Assert.Equal("Kept", posting.Title);
    Assert.Equal("https://x.example/3", posting.Url);
  }
}
