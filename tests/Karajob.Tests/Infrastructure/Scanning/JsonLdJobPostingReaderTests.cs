using System.Net;
using System.Text;
using Karajob.Application.Scanning;
using Karajob.Infrastructure.Scanning;
using Microsoft.Extensions.Logging.Abstractions;

namespace Karajob.Tests.Infrastructure.Scanning;

public class JsonLdJobPostingReaderTests
{
  private const string PageUrl = "https://remotegamejobs.com/jobs/gardens-gameplay-engineer-remote-job";
  private const int Megabyte = 1024 * 1024;

  private const string FullPosting = """
    {
      "@context": "https://schema.org/",
      "@type": "JobPosting",
      "title": "Gameplay Engineer",
      "description": "<p>Build <strong>games</strong></p>",
      "jobLocationType": "TELECOMMUTE",
      "hiringOrganization": {
        "@type": "Organization",
        "name": "Gardens",
        "sameAs": "https://gardens.dev",
        "url": "https://remotegamejobs.com/companies/gardens"
      }
    }
    """;

  [Fact]
  public async Task ReadAsync_FullJobPosting_ReturnsAllFields()
  {
    var page = await ReadAsync(Page(FullPosting));

    Assert.Equal(new JobPostingPage("Gameplay Engineer", "Gardens", "https://gardens.dev", "Build **games**", true), page);
  }

  [Fact]
  public async Task ReadAsync_Always_RequestsThePageUrl()
  {
    var handler = Respond(Page(FullPosting));

    await ReaderFor(handler).ReadAsync(PageUrl);

    Assert.Equal([PageUrl], handler.Requests);
  }

  [Fact]
  public async Task ReadAsync_ScriptTagWithOtherAttributes_IsFound()
  {
    var html = $"""<html><head><script id="job" type="application/ld+json" data-x="1">{FullPosting}</script></head></html>""";

    var page = await ReadAsync(html);

    Assert.Equal("Gameplay Engineer", page?.Title);
  }

  [Theory]
  [InlineData("""[{"@type":"Organization","name":"Site"},{"@type":"JobPosting","title":"Found"}]""")]
  [InlineData("""{"@context":"https://schema.org","@graph":[{"@type":"WebSite","name":"Site"},{"@type":"JobPosting","title":"Found"}]}""")]
  [InlineData("""{"@type":["Thing","JobPosting"],"title":"Found"}""")]
  public async Task ReadAsync_JobPostingNestedOrTypedByArray_IsFound(string json)
  {
    var page = await ReadAsync(Page(json));

    Assert.Equal("Found", page?.Title);
  }

  [Fact]
  public async Task ReadAsync_SeveralScriptBlocks_FirstJobPostingWins()
  {
    var page = await ReadAsync(Page(
      """{"@type":"BreadcrumbList","title":"Crumbs"}""",
      """{"@type":"JobPosting","title":"First"}""",
      """{"@type":"JobPosting","title":"Second"}"""));

    Assert.Equal("First", page?.Title);
  }

  [Fact]
  public async Task ReadAsync_BrokenJsonBlock_IsIgnoredAndLaterBlockRead()
  {
    var page = await ReadAsync(Page("""{"@type": "JobPosting", """, """{"@type":"JobPosting","title":"Found"}"""));

    Assert.Equal("Found", page?.Title);
  }

  [Fact]
  public async Task ReadAsync_PostingWithOnlyType_ReturnsNullFields()
  {
    var page = await ReadAsync(Page("""{"@type":"JobPosting"}"""));

    Assert.Equal(new JobPostingPage(null, null, null, null, false), page);
  }

  [Fact]
  public async Task ReadAsync_BlankValues_AreNull()
  {
    var page = await ReadAsync(Page(
      """{"@type":"JobPosting","title":"  ","description":"   ","hiringOrganization":{"name":"","sameAs":" ","url":""}}"""));

    Assert.Equal(new JobPostingPage(null, null, null, null, false), page);
  }

  [Fact]
  public async Task ReadAsync_HiringOrganizationAsString_IsCompanyName()
  {
    var page = await ReadAsync(Page("""{"@type":"JobPosting","hiringOrganization":"Gardens"}"""));

    Assert.Equal("Gardens", page?.CompanyName);
    Assert.Null(page?.CompanyWebsite);
  }

  [Theory]
  [InlineData("""{"name":"Gardens","sameAs":["https://gardens.dev","https://other.example.com"]}""", "https://gardens.dev")]
  [InlineData("""{"name":"Gardens","url":"https://gardens.dev"}""", "https://gardens.dev")]
  [InlineData("""{"name":"Gardens","sameAs":"https://gardens.dev","url":"https://other.example.com"}""", "https://gardens.dev")]
  public async Task ReadAsync_CompanyWebsite_PrefersSameAsThenUrl(string organization, string expected)
  {
    var page = await ReadAsync(Page($$"""{"@type":"JobPosting","hiringOrganization":{{organization}}}"""));

    Assert.Equal(expected, page?.CompanyWebsite);
  }

  [Fact]
  public async Task ReadAsync_EntityEscapedHtmlDescription_IsConvertedToMarkdown()
  {
    var page = await ReadAsync(Page("""{"@type":"JobPosting","description":"&lt;p&gt;Hi &lt;strong&gt;there&lt;/strong&gt;&lt;/p&gt;"}"""));

    Assert.Equal("Hi **there**", page?.Description);
  }

  [Theory]
  [InlineData("""{"@type":"JobPosting","jobLocationType":"TELECOMMUTE"}""", true)]
  [InlineData("""{"@type":"JobPosting","jobLocationType":"telecommute"}""", true)]
  [InlineData("""{"@type":"JobPosting","jobLocationType":["ONSITE","TELECOMMUTE"]}""", true)]
  [InlineData("""{"@type":"JobPosting","jobLocationType":"ONSITE"}""", false)]
  [InlineData("""{"@type":"JobPosting"}""", false)]
  public async Task ReadAsync_JobLocationType_DefinesIsRemote(string json, bool expected)
  {
    var page = await ReadAsync(Page(json));

    Assert.NotNull(page);
    Assert.Equal(expected, page.IsRemote);
  }

  [Theory]
  [InlineData("""{"@type":"Organization","name":"Gardens"}""")]
  [InlineData("""{"@graph":[{"@type":"WebPage"}]}""")]
  [InlineData("not json")]
  public async Task ReadAsync_NoJobPosting_ReturnsNull(string json)
  {
    Assert.Null(await ReadAsync(Page(json)));
  }

  [Fact]
  public async Task ReadAsync_PageWithoutJsonLd_ReturnsNull()
  {
    Assert.Null(await ReadAsync("<html><head><title>Gameplay Engineer</title></head><body></body></html>"));
  }

  [Theory]
  [InlineData(HttpStatusCode.NotFound)]
  [InlineData(HttpStatusCode.Forbidden)]
  [InlineData(HttpStatusCode.InternalServerError)]
  public async Task ReadAsync_NonSuccessStatus_ReturnsNull(HttpStatusCode status)
  {
    var handler = new FakeAtsHandler((_, _) => new HttpResponseMessage(status)
    {
      Content = new StringContent(Page(FullPosting), Encoding.UTF8, "text/html"),
    });

    Assert.Null(await ReaderFor(handler).ReadAsync(PageUrl));
  }

  [Fact]
  public async Task ReadAsync_HttpRequestException_ReturnsNull()
  {
    var reader = ReaderFor(FakeAtsHandler.Throws(new HttpRequestException("boom")));

    Assert.Null(await reader.ReadAsync(PageUrl));
  }

  [Fact]
  public async Task ReadAsync_TimeoutWithoutCallerCancellation_ReturnsNull()
  {
    var reader = ReaderFor(FakeAtsHandler.Throws(new TaskCanceledException("timeout")));

    Assert.Null(await reader.ReadAsync(PageUrl));
  }

  [Fact]
  public async Task ReadAsync_CallerTokenCancelled_ThrowsOperationCanceled()
  {
    using var cts = new CancellationTokenSource();
    await cts.CancelAsync();
    var reader = ReaderFor(Respond(Page(FullPosting)));

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reader.ReadAsync(PageUrl, cts.Token));
  }

  [Fact]
  public async Task ReadAsync_PageOverTwoMegabytesWithPostingAtTheStart_IsFound()
  {
    var page = await ReadAsync(Page(FullPosting) + new string('a', 3 * Megabyte));

    Assert.Equal("Gameplay Engineer", page?.Title);
  }

  [Fact]
  public async Task ReadAsync_PostingBeyondTwoMegabytes_IsNotRead()
  {
    var page = await ReadAsync(new string('a', 3 * Megabyte) + Page(FullPosting));

    Assert.Null(page);
  }

  private static string Page(params string[] blocks)
  {
    var scripts = string.Concat(blocks.Select(b => $"""<script type="application/ld+json">{b}</script>"""));
    return $"<!DOCTYPE html><html><head>{scripts}</head><body><h1>Job</h1></body></html>";
  }

  private static FakeAtsHandler Respond(string html)
  {
    return new FakeAtsHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
    {
      Content = new StringContent(html, Encoding.UTF8, "text/html"),
    });
  }

  private static JsonLdJobPostingReader ReaderFor(HttpMessageHandler handler)
  {
    return new JsonLdJobPostingReader(new HttpClient(handler), NullLogger<JsonLdJobPostingReader>.Instance);
  }

  private static Task<JobPostingPage?> ReadAsync(string html)
  {
    return ReaderFor(Respond(html)).ReadAsync(PageUrl);
  }
}
