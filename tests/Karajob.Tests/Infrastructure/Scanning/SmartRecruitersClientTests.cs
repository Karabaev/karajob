using System.Net;
using Karajob.Domain.Companies;

namespace Karajob.Tests.Infrastructure.Scanning;

public class SmartRecruitersClientTests
{
  private const string FirstPage = "https://api.smartrecruiters.com/v1/companies/boschgroup/postings?limit=100&offset=0&status=PUBLIC";
  private const string SecondPage = "https://api.smartrecruiters.com/v1/companies/boschgroup/postings?limit=100&offset=2&status=PUBLIC";
  private const string PostingUrl = "https://api.smartrecruiters.com/v1/companies/boschgroup/postings/744000164782524";

  private static readonly AtsBoard Board = new(AtsProvider.SmartRecruiters, "boschgroup");

  private static string Page(int offset, int totalFound, string items)
  {
    return $$"""{"offset":{{offset}},"limit":100,"totalFound":{{totalFound}},"content":[{{items}}]}""";
  }

  private static string Item(string fullLocation, bool remote)
  {
    return $$$"""
      {"id":"1","name":"T","releasedDate":"2026-01-02T03:04:05.000Z","company":{"identifier":"Acme","name":"Acme"},
      "location":{"fullLocation":"{{{fullLocation}}}","remote":{{{remote.ToString().ToLowerInvariant()}}}}}
      """;
  }

  [Fact]
  public async Task FetchPostingsAsync_TwoPages_AdvancesOffsetByReceivedItemsAndStopsAtTotalFound()
  {
    var handler = AtsFixtures.HandlerFor(AtsProvider.SmartRecruiters);

    var result = await AtsFixtures.SmartRecruiters(handler).FetchPostingsAsync(Board);

    Assert.Equal([FirstPage, SecondPage], handler.Requests);
    Assert.Equal(4, result.Postings.Count);
  }

  [Fact]
  public async Task FetchPostingsAsync_EmptyPage_StopsPaging()
  {
    var handler = FakeAtsHandler.Sequence(AtsFixtures.Read(AtsFixtures.SmartRecruitersPage1).Replace("\"totalFound\": 4", "\"totalFound\": 100"), Page(2, 100, ""));

    var result = await AtsFixtures.SmartRecruiters(handler).FetchPostingsAsync(Board);

    Assert.Equal(2, handler.Requests.Count);
    Assert.Equal(2, result.Postings.Count);
  }

  [Fact]
  public async Task FetchPostingsAsync_Fixture_MapsIdTitleAndBuildsPublicUrl()
  {
    var result = await AtsFixtures.SmartRecruiters(AtsFixtures.HandlerFor(AtsProvider.SmartRecruiters)).FetchPostingsAsync(Board);

    var first = result.Postings[0];
    Assert.Equal("744000164782524", first.ExternalId);
    Assert.Equal("ASSISTENTE ADMINISTRATIVO JR (36770) - VAGA AFIRMATIVA PARA PESSOAS COM DEFICIÊNCIA- PART TIME", first.Title);
    Assert.Equal("https://jobs.smartrecruiters.com/BoschGroup/744000164782524", first.Url);
  }

  [Fact]
  public async Task FetchPostingsAsync_LocationWithBlankSegment_DropsTheBlank()
  {
    var result = await AtsFixtures.SmartRecruiters(AtsFixtures.HandlerFor(AtsProvider.SmartRecruiters)).FetchPostingsAsync(Board);

    Assert.Equal("Joinville, SC, Brazil", result.Postings[0].Location);
    Assert.Equal("Cacia, Aveiro, Portugal", result.Postings[3].Location);
  }

  [Fact]
  public async Task FetchPostingsAsync_RemoteLocation_IsRemote()
  {
    var handler = FakeAtsHandler.Json(Page(0, 1, Item("Berlin, Germany", true)));

    var result = await AtsFixtures.SmartRecruiters(handler).FetchPostingsAsync(Board);

    Assert.True(Assert.Single(result.Postings).IsRemote);
  }

  [Fact]
  public async Task FetchPostingsAsync_Fixture_IsNotRemoteAndHasNoDescription()
  {
    var result = await AtsFixtures.SmartRecruiters(AtsFixtures.HandlerFor(AtsProvider.SmartRecruiters)).FetchPostingsAsync(Board);

    Assert.All(result.Postings, p =>
    {
      Assert.False(p.IsRemote);
      Assert.Null(p.Description);
    });
  }

  [Fact]
  public async Task FetchPostingsAsync_ReleasedDate_IsUtc()
  {
    var result = await AtsFixtures.SmartRecruiters(AtsFixtures.HandlerFor(AtsProvider.SmartRecruiters)).FetchPostingsAsync(Board);

    Assert.Equal(new DateTime(2026, 12, 2, 12, 10, 26, 897, DateTimeKind.Utc), result.Postings[0].PublishedAt);
  }

  [Fact]
  public async Task FetchDescriptionAsync_Posting_RequestsPostingEndpoint()
  {
    var handler = FakeAtsHandler.Json(AtsFixtures.Read(AtsFixtures.SmartRecruitersPosting));

    await AtsFixtures.SmartRecruiters(handler).FetchDescriptionAsync(Board, "744000164782524");

    Assert.Equal([PostingUrl], handler.Requests);
  }

  [Fact]
  public async Task FetchDescriptionAsync_Posting_ReturnsSectionsAsMarkdownInOrder()
  {
    var handler = FakeAtsHandler.Json(AtsFixtures.Read(AtsFixtures.SmartRecruitersPosting));

    var description = await AtsFixtures.SmartRecruiters(handler).FetchDescriptionAsync(Board, "744000164782524");

    Assert.NotNull(description);
    var job = description.IndexOf("## Descrição da vaga", StringComparison.Ordinal);
    var qualifications = description.IndexOf("## Qualificações", StringComparison.Ordinal);
    var additional = description.IndexOf("## Informações adicionais", StringComparison.Ordinal);
    Assert.True(job >= 0 && job < qualifications && qualifications < additional);
  }

  [Fact]
  public async Task FetchDescriptionAsync_Posting_ConvertsSectionHtmlAndSkipsCompanyDescription()
  {
    var handler = FakeAtsHandler.Json(AtsFixtures.Read(AtsFixtures.SmartRecruitersPosting));

    var description = await AtsFixtures.SmartRecruiters(handler).FetchDescriptionAsync(Board, "744000164782524");

    Assert.NotNull(description);
    Assert.Contains("Principais responsabilidades", description);
    Assert.DoesNotContain("<p", description);
    Assert.DoesNotContain("<li", description);
    Assert.DoesNotContain("Descrição da empresa", description);
  }

  [Theory]
  [InlineData(HttpStatusCode.NotFound)]
  [InlineData(HttpStatusCode.InternalServerError)]
  public async Task FetchDescriptionAsync_HttpFailure_ReturnsNull(HttpStatusCode status)
  {
    var description = await AtsFixtures.SmartRecruiters(FakeAtsHandler.Status(status)).FetchDescriptionAsync(Board, "744000164782524");

    Assert.Null(description);
  }

  [Fact]
  public async Task FetchDescriptionAsync_NotJson_ReturnsNull()
  {
    var description = await AtsFixtures.SmartRecruiters(FakeAtsHandler.Json("not json")).FetchDescriptionAsync(Board, "744000164782524");

    Assert.Null(description);
  }

  [Fact]
  public async Task FetchDescriptionAsync_CallerTokenCancelled_ThrowsOperationCanceled()
  {
    var client = AtsFixtures.SmartRecruiters(FakeAtsHandler.Json(AtsFixtures.Read(AtsFixtures.SmartRecruitersPosting)));
    using var cts = new CancellationTokenSource();
    await cts.CancelAsync();

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.FetchDescriptionAsync(Board, "744000164782524", cts.Token));
  }
}
