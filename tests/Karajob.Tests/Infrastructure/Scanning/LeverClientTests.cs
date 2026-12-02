using System.Net;
using System.Text.Json.Nodes;
using Karajob.Application.Scanning;
using Karajob.Domain.Companies;

namespace Karajob.Tests.Infrastructure.Scanning;

public class LeverClientTests
{
  private const string GlobalFirstPage = "https://api.lever.co/v0/postings/palantir?mode=json&limit=100&skip=0";

  private static readonly AtsBoard Board = new(AtsProvider.Lever, "palantir");

  private static string FullPage()
  {
    var template = JsonNode.Parse(AtsFixtures.Read(AtsFixtures.LeverPage1))!.AsArray()[0]!;
    var page = new JsonArray();
    for (var i = 0; i < 100; i++)
    {
      var item = template.DeepClone();
      item["id"] = $"synthetic-{i}";
      page.Add(item);
    }

    return page.ToJsonString();
  }

  private static string Posting(string id, string text, string url, string location = "Berlin", string workplaceType = "onsite")
  {
    return $$"""
      {"id":"{{id}}","text":"{{text}}","hostedUrl":"{{url}}","categories":{"location":"{{location}}"},
      "workplaceType":"{{workplaceType}}","createdAt":1700000000000,"description":"<div>d</div>","lists":[],"additional":""}
      """;
  }

  [Fact]
  public async Task FetchPostingsAsync_GlobalBoard_RequestsFirstPageOnApiHost()
  {
    var handler = FakeAtsHandler.Json(AtsFixtures.Read(AtsFixtures.LeverPage1));

    await AtsFixtures.Lever(handler).FetchPostingsAsync(Board);

    Assert.Equal([GlobalFirstPage], handler.Requests);
  }

  [Fact]
  public async Task FetchPostingsAsync_EuBoard_RequestsEuApiHost()
  {
    var handler = FakeAtsHandler.Json(AtsFixtures.Read(AtsFixtures.LeverPage1));

    await AtsFixtures.Lever(handler).FetchPostingsAsync(new AtsBoard(AtsProvider.Lever, "palantir", AtsRegion.Eu));

    Assert.Equal(["https://api.eu.lever.co/v0/postings/palantir?mode=json&limit=100&skip=0"], handler.Requests);
  }

  [Fact]
  public async Task FetchPostingsAsync_ShortPage_EndsPagingAfterOneRequest()
  {
    var handler = FakeAtsHandler.Json(AtsFixtures.Read(AtsFixtures.LeverPage1));

    var result = await AtsFixtures.Lever(handler).FetchPostingsAsync(Board);

    Assert.Single(handler.Requests);
    Assert.Equal(2, result.Postings.Count);
  }

  [Fact]
  public async Task FetchPostingsAsync_FullPageThenShortPage_AdvancesSkipAndCombinesPages()
  {
    var handler = FakeAtsHandler.Sequence(FullPage(), AtsFixtures.Read(AtsFixtures.LeverPage2));

    var result = await AtsFixtures.Lever(handler).FetchPostingsAsync(Board);

    Assert.Equal(
      [GlobalFirstPage, "https://api.lever.co/v0/postings/palantir?mode=json&limit=100&skip=100"],
      handler.Requests);
    Assert.Equal(102, result.Postings.Count);
  }

  [Fact]
  public async Task FetchPostingsAsync_AlwaysFullPages_StopsAtPageCap()
  {
    var handler = FakeAtsHandler.Json(FullPage());

    var result = await AtsFixtures.Lever(handler).FetchPostingsAsync(Board);

    Assert.Equal(50, handler.Requests.Count);
    Assert.True(result.IsSuccess);
  }

  [Fact]
  public async Task FetchPostingsAsync_GlobalNotFound_DoesNotFallBackToEu()
  {
    var handler = FakeAtsHandler.Status(HttpStatusCode.NotFound);

    var result = await AtsFixtures.Lever(handler).FetchPostingsAsync(Board);

    Assert.Equal(AtsFetchError.NotFound, result.Error);
    Assert.Equal([GlobalFirstPage], handler.Requests);
  }

  [Fact]
  public async Task FetchPostingsAsync_Fixture_MapsIdTitleUrlAndLocation()
  {
    var result = await AtsFixtures.Lever(AtsFixtures.HandlerFor(AtsProvider.Lever)).FetchPostingsAsync(Board);

    var first = result.Postings[0];
    Assert.Equal("6ed76ce8-4156-4b60-b120-403538bd66cd", first.ExternalId);
    Assert.Equal("Administrative Business Partner", first.Title);
    Assert.Equal("https://jobs.lever.co/palantir/6ed76ce8-4156-4b60-b120-403538bd66cd", first.Url);
    Assert.Equal("Singapore, Singapore", first.Location);
  }

  [Fact]
  public async Task FetchPostingsAsync_WorkplaceTypeRemote_IsRemote()
  {
    var result = await AtsFixtures.Lever(FakeAtsHandler.Json(AtsFixtures.Read(AtsFixtures.LeverPage2))).FetchPostingsAsync(Board);

    Assert.True(result.Postings.Single(p => p.Title == "American Tech Fellowship").IsRemote);
  }

  [Fact]
  public async Task FetchPostingsAsync_HybridAndOnsite_AreNotRemote()
  {
    var result = await AtsFixtures.Lever(AtsFixtures.HandlerFor(AtsProvider.Lever)).FetchPostingsAsync(Board);

    Assert.NotEmpty(result.Postings);
    Assert.All(result.Postings, p => Assert.False(p.IsRemote));
  }

  [Fact]
  public async Task FetchPostingsAsync_LocationMentionsRemote_IsRemote()
  {
    var json = $"[{Posting("1", "T", "https://jobs.lever.co/x/1", "Remote - EMEA", "unspecified")}]";

    var result = await AtsFixtures.Lever(FakeAtsHandler.Json(json)).FetchPostingsAsync(Board);

    Assert.True(Assert.Single(result.Postings).IsRemote);
  }

  [Fact]
  public async Task FetchPostingsAsync_WorkplaceTypeIsCaseInsensitive()
  {
    var json = $"[{Posting("1", "T", "https://jobs.lever.co/x/1", "Berlin", "Remote")}]";

    var result = await AtsFixtures.Lever(FakeAtsHandler.Json(json)).FetchPostingsAsync(Board);

    Assert.True(Assert.Single(result.Postings).IsRemote);
  }

  [Fact]
  public async Task FetchPostingsAsync_Description_IncludesListHeadingsItemsAndAdditional()
  {
    var result = await AtsFixtures.Lever(AtsFixtures.HandlerFor(AtsProvider.Lever)).FetchPostingsAsync(Board);

    var description = result.Postings[0].Description!;
    Assert.Contains("Administrative Business Partner (Foundry)", description);
    Assert.Contains("- Provide administrative support to a portfolio of individuals/teams across the business.", description);
    Assert.Contains("Palantir is particularly interested in applicants who have a current right to work in Singapore", description);
  }

  [Fact]
  public async Task FetchPostingsAsync_Description_ListHeadingComesAfterBodyAndBeforeAdditional()
  {
    var result = await AtsFixtures.Lever(AtsFixtures.HandlerFor(AtsProvider.Lever)).FetchPostingsAsync(Board);

    var description = result.Postings[0].Description!;
    var body = description.IndexOf("A World-Changing Company", StringComparison.Ordinal);
    var heading = description.IndexOf("Administrative Business Partner (Foundry)", StringComparison.Ordinal);
    var additional = description.IndexOf("Palantir is particularly interested", StringComparison.Ordinal);
    Assert.True(body >= 0 && body < heading && heading < additional);
  }

  [Fact]
  public async Task FetchPostingsAsync_CreatedAt_IsUnixMillisecondsAsUtc()
  {
    var result = await AtsFixtures.Lever(AtsFixtures.HandlerFor(AtsProvider.Lever)).FetchPostingsAsync(Board);

    Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1786469891368).UtcDateTime, result.Postings[0].PublishedAt);
  }

  [Fact]
  public async Task FetchPostingsAsync_PostingsWithoutTitleOrUrl_AreSkippedAndValuesTrimmed()
  {
    var json = $"[{Posting("1", " ", "https://jobs.lever.co/x/1")},{Posting("2", "No url", "")},{Posting(" 3 ", "  Kept ", " https://jobs.lever.co/x/3 ")}]";

    var result = await AtsFixtures.Lever(FakeAtsHandler.Json(json)).FetchPostingsAsync(Board);

    var posting = Assert.Single(result.Postings);
    Assert.Equal("3", posting.ExternalId);
    Assert.Equal("Kept", posting.Title);
    Assert.Equal("https://jobs.lever.co/x/3", posting.Url);
  }
}
