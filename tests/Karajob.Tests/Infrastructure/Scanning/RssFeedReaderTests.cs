using System.Net;
using System.Text;
using Karajob.Application.Scanning;
using Karajob.Infrastructure.Scanning;
using Microsoft.Extensions.Logging.Abstractions;

namespace Karajob.Tests.Infrastructure.Scanning;

public class RssFeedReaderTests
{
  private const string FeedUrl = "https://remotegamejobs.com/rss";
  private const string JobUrl = "https://remotegamejobs.com/jobs/gardens-gameplay-engineer-remote-job";
  private const string JobTitle = "Gardens is hiring Gameplay Engineer (Remote Job)";
  private const int Megabyte = 1024 * 1024;

  [Fact]
  public async Task ReadAsync_RssFeed_ReturnsEntryWithTitleLinkDescriptionAndDate()
  {
    var result = await ReadAsync(Rss(Item(
      JobTitle,
      JobUrl,
      "<![CDATA[<p>Build <strong>games</strong></p>]]>",
      "Mon, 07 Dec 2026 14:30:00 +0000")));

    Assert.True(result.IsSuccess);
    var entry = Assert.Single(result.Entries);
    Assert.Equal(JobTitle, entry.Title);
    Assert.Equal(JobUrl, entry.Url);
    Assert.Equal("Build **games**", entry.Description);
    Assert.Equal(new DateTime(2026, 12, 7, 14, 30, 0, DateTimeKind.Utc), entry.PublishedAt);
  }

  [Fact]
  public async Task ReadAsync_Always_RequestsTheFeedUrl()
  {
    var handler = Respond(Rss());

    await ReaderFor(handler).ReadAsync(FeedUrl);

    Assert.Equal([FeedUrl], handler.Requests);
  }

  [Fact]
  public async Task ReadAsync_SeveralItems_ReturnsThemInFeedOrder()
  {
    var result = await ReadAsync(Rss(Item("First", JobUrl + "-1"), Item("Second", JobUrl + "-2")));

    Assert.Equal(["First", "Second"], result.Entries.Select(e => e.Title));
  }

  [Fact]
  public async Task ReadAsync_EntityEscapedHtmlDescription_IsConvertedToMarkdown()
  {
    var result = await ReadAsync(Rss(Item(JobTitle, JobUrl, "&lt;p&gt;Hello &lt;strong&gt;world&lt;/strong&gt;&lt;/p&gt;")));

    Assert.Equal("Hello **world**", Assert.Single(result.Entries).Description);
  }

  [Fact]
  public async Task ReadAsync_PlainTextDescription_IsKept()
  {
    var result = await ReadAsync(Rss(Item(JobTitle, JobUrl, "Remote gameplay role")));

    Assert.Equal("Remote gameplay role", Assert.Single(result.Entries).Description);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("<![CDATA[   ]]>")]
  public async Task ReadAsync_MissingOrBlankDescription_IsNull(string? description)
  {
    var result = await ReadAsync(Rss(Item(JobTitle, JobUrl, description)));

    Assert.Null(Assert.Single(result.Entries).Description);
  }

  [Fact]
  public async Task ReadAsync_TitleAndLinkWithSurroundingWhitespace_AreTrimmed()
  {
    var result = await ReadAsync(Rss(Item($"\n   {JobTitle}  \n", $"\n  {JobUrl}  \n")));

    var entry = Assert.Single(result.Entries);
    Assert.Equal(JobTitle, entry.Title);
    Assert.Equal(JobUrl, entry.Url);
  }

  [Fact]
  public async Task ReadAsync_LinkWithTrackingAndMixedCase_IsReturnedExactlyAsGiven()
  {
    const string raw = "http://www.RemoteGameJobs.com/jobs/Gardens/?utm_source=rss&amp;id=7#apply";

    var result = await ReadAsync(Rss(Item(JobTitle, raw)));

    Assert.Equal("http://www.RemoteGameJobs.com/jobs/Gardens/?utm_source=rss&id=7#apply", Assert.Single(result.Entries).Url);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task ReadAsync_EntryWithoutTitle_IsSkipped(string? title)
  {
    var result = await ReadAsync(Rss(Item(title, JobUrl + "-untitled"), Item(JobTitle, JobUrl)));

    Assert.Equal(JobUrl, Assert.Single(result.Entries).Url);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("/jobs/relative")]
  [InlineData("jobs/relative")]
  [InlineData("mailto:jobs@example.com")]
  [InlineData("ftp://example.com/job")]
  public async Task ReadAsync_EntryWithoutAbsoluteWebLink_IsSkipped(string? link)
  {
    var result = await ReadAsync(Rss(Item("Broken", link), Item(JobTitle, JobUrl)));

    Assert.Equal(JobTitle, Assert.Single(result.Entries).Title);
  }

  [Theory]
  [InlineData("Mon, 07 Dec 2026 14:30:00 GMT", 14, 30)]
  [InlineData("Mon, 07 Dec 2026 14:30:00 +0200", 12, 30)]
  [InlineData("Mon, 07 Dec 2026 14:30:00 -0500", 19, 30)]
  [InlineData("07 Dec 2026 14:30:00 +0000", 14, 30)]
  public async Task ReadAsync_RssPubDate_IsConvertedToUtc(string pubDate, int hour, int minute)
  {
    var result = await ReadAsync(Rss(Item(JobTitle, JobUrl, pubDate: pubDate)));

    var published = Assert.Single(result.Entries).PublishedAt;
    Assert.Equal(new DateTime(2026, 12, 7, hour, minute, 0), published);
    Assert.Equal(DateTimeKind.Utc, published!.Value.Kind);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("yesterday")]
  public async Task ReadAsync_MissingOrUnparsableDate_KeepsEntryWithoutDate(string? pubDate)
  {
    var result = await ReadAsync(Rss(Item(JobTitle, JobUrl, pubDate: pubDate)));

    Assert.Null(Assert.Single(result.Entries).PublishedAt);
  }

  [Fact]
  public async Task ReadAsync_AtomFeed_ReturnsEntryWithAlternateLinkSummaryAndPublished()
  {
    var result = await ReadAsync(Atom($"""
      <entry>
        <title>  {JobTitle} </title>
        <link rel="self" href="https://remotegamejobs.com/api/jobs/1"/>
        <link rel="alternate" href="{JobUrl}"/>
        <summary type="html">&lt;p&gt;Build &lt;strong&gt;games&lt;/strong&gt;&lt;/p&gt;</summary>
        <published>2026-12-07T14:30:00+02:00</published>
        <updated>2026-12-08T09:00:00Z</updated>
      </entry>
      """));

    Assert.True(result.IsSuccess);
    var entry = Assert.Single(result.Entries);
    Assert.Equal(JobTitle, entry.Title);
    Assert.Equal(JobUrl, entry.Url);
    Assert.Equal("Build **games**", entry.Description);
    Assert.Equal(new DateTime(2026, 12, 7, 12, 30, 0), entry.PublishedAt);
    Assert.Equal(DateTimeKind.Utc, entry.PublishedAt!.Value.Kind);
  }

  [Fact]
  public async Task ReadAsync_AtomLinkWithoutRel_IsUsed()
  {
    var result = await ReadAsync(Atom($"""<entry><title>{JobTitle}</title><link href="{JobUrl}"/></entry>"""));

    Assert.Equal(JobUrl, Assert.Single(result.Entries).Url);
  }

  [Fact]
  public async Task ReadAsync_AtomEntryWithContentAndUpdatedOnly_UsesThem()
  {
    var result = await ReadAsync(Atom($"""
      <entry>
        <title>{JobTitle}</title>
        <link href="{JobUrl}"/>
        <content type="html">&lt;p&gt;From content&lt;/p&gt;</content>
        <updated>2026-12-08T09:00:00Z</updated>
      </entry>
      """));

    var entry = Assert.Single(result.Entries);
    Assert.Equal("From content", entry.Description);
    Assert.Equal(new DateTime(2026, 12, 8, 9, 0, 0), entry.PublishedAt);
    Assert.Equal(DateTimeKind.Utc, entry.PublishedAt!.Value.Kind);
  }

  [Fact]
  public async Task ReadAsync_AtomEntryWithOnlyNonAlternateLink_IsSkipped()
  {
    var result = await ReadAsync(Atom($"""<entry><title>{JobTitle}</title><link rel="self" href="{JobUrl}"/></entry>"""));

    Assert.True(result.IsSuccess);
    Assert.Empty(result.Entries);
  }

  [Fact]
  public async Task ReadAsync_RssFeedWithoutItems_ReturnsEmptySuccess()
  {
    var result = await ReadAsync(Rss());

    Assert.True(result.IsSuccess);
    Assert.Empty(result.Entries);
  }

  [Fact]
  public async Task ReadAsync_AtomFeedWithoutEntries_ReturnsEmptySuccess()
  {
    var result = await ReadAsync(Atom(string.Empty));

    Assert.True(result.IsSuccess);
    Assert.Empty(result.Entries);
  }

  [Fact]
  public async Task ReadAsync_NotFound_ReturnsNotFoundFailure()
  {
    var result = await ReaderFor(FakeAtsHandler.Status(HttpStatusCode.NotFound)).ReadAsync(FeedUrl);

    AssertFailure(AtsFetchError.NotFound, result);
  }

  [Theory]
  [InlineData(HttpStatusCode.Forbidden)]
  [InlineData(HttpStatusCode.InternalServerError)]
  [InlineData(HttpStatusCode.ServiceUnavailable)]
  public async Task ReadAsync_OtherNonSuccessStatus_ReturnsHttpErrorFailure(HttpStatusCode status)
  {
    var result = await ReaderFor(FakeAtsHandler.Status(status)).ReadAsync(FeedUrl);

    AssertFailure(AtsFetchError.HttpError, result);
  }

  [Fact]
  public async Task ReadAsync_HttpRequestException_ReturnsHttpErrorFailure()
  {
    var result = await ReaderFor(FakeAtsHandler.Throws(new HttpRequestException("boom"))).ReadAsync(FeedUrl);

    AssertFailure(AtsFetchError.HttpError, result);
  }

  [Fact]
  public async Task ReadAsync_TimeoutWithoutCallerCancellation_ReturnsTimeoutFailure()
  {
    var result = await ReaderFor(FakeAtsHandler.Throws(new TaskCanceledException("timeout"))).ReadAsync(FeedUrl);

    AssertFailure(AtsFetchError.Timeout, result);
  }

  [Fact]
  public async Task ReadAsync_CallerTokenCancelled_ThrowsOperationCanceled()
  {
    using var cts = new CancellationTokenSource();
    await cts.CancelAsync();
    var reader = ReaderFor(Respond(Rss()));

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reader.ReadAsync(FeedUrl, cts.Token));
  }

  [Theory]
  [InlineData("not xml at all")]
  [InlineData("")]
  [InlineData("<rss version=\"2.0\"><channel><item>")]
  public async Task ReadAsync_MalformedXml_ReturnsInvalidResponseFailure(string body)
  {
    var result = await ReadAsync(body);

    AssertFailure(AtsFetchError.InvalidResponse, result);
  }

  [Fact]
  public async Task ReadAsync_DocumentWithDtd_ReturnsInvalidResponseFailure()
  {
    var result = await ReadAsync($"""
      <?xml version="1.0"?>
      <!DOCTYPE rss [<!ENTITY job "Gameplay Engineer">]>
      <rss version="2.0"><channel><item><title>&job;</title><link>{JobUrl}</link></item></channel></rss>
      """);

    AssertFailure(AtsFetchError.InvalidResponse, result);
  }

  [Theory]
  [InlineData("<html><body><p>Not a feed</p></body></html>")]
  [InlineData("<urlset><url><loc>https://example.com</loc></url></urlset>")]
  public async Task ReadAsync_XmlThatIsNeitherRssNorAtom_ReturnsInvalidResponseFailure(string body)
  {
    var result = await ReadAsync(body);

    AssertFailure(AtsFetchError.InvalidResponse, result);
  }

  [Fact]
  public async Task ReadAsync_BodyOverFiveMegabytes_ReturnsInvalidResponseFailure()
  {
    var result = await ReadAsync(Rss(Item(JobTitle, JobUrl, new string('a', 6 * Megabyte))));

    AssertFailure(AtsFetchError.InvalidResponse, result);
  }

  [Fact]
  public async Task ReadAsync_LargeBodyUnderFiveMegabytes_IsRead()
  {
    var result = await ReadAsync(Rss(Item(JobTitle, JobUrl), $"<!--{new string('a', 4 * Megabyte)}-->"));

    Assert.True(result.IsSuccess);
    Assert.Single(result.Entries);
  }

  private static string Item(string? title, string? link, string? description = null, string? pubDate = null)
  {
    var builder = new StringBuilder("<item>");
    if (title is not null)
    {
      builder.Append($"<title>{title}</title>");
    }

    if (link is not null)
    {
      builder.Append($"<link>{link}</link>");
    }

    if (description is not null)
    {
      builder.Append($"<description>{description}</description>");
    }

    if (pubDate is not null)
    {
      builder.Append($"<pubDate>{pubDate}</pubDate>");
    }

    return builder.Append("</item>").ToString();
  }

  private static string Rss(params string[] items)
  {
    return $"""
      <?xml version="1.0" encoding="UTF-8"?>
      <rss version="2.0">
        <channel>
          <title>Remote Game Jobs</title>
          <link>https://remotegamejobs.com</link>
          <description>Latest remote game jobs</description>
          {string.Concat(items)}
        </channel>
      </rss>
      """;
  }

  private static string Atom(string entries)
  {
    return $"""
      <?xml version="1.0" encoding="UTF-8"?>
      <feed xmlns="http://www.w3.org/2005/Atom">
        <title>Remote Game Jobs</title>
        <link href="https://remotegamejobs.com"/>
        {entries}
      </feed>
      """;
  }

  private static FakeAtsHandler Respond(string body)
  {
    return new FakeAtsHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
    {
      Content = new StringContent(body, Encoding.UTF8, "application/rss+xml"),
    });
  }

  private static RssFeedReader ReaderFor(HttpMessageHandler handler)
  {
    return new RssFeedReader(new HttpClient(handler), NullLogger<RssFeedReader>.Instance);
  }

  private static Task<JobFeedResult> ReadAsync(string body)
  {
    return ReaderFor(Respond(body)).ReadAsync(FeedUrl);
  }

  private static void AssertFailure(AtsFetchError expected, JobFeedResult result)
  {
    Assert.False(result.IsSuccess);
    Assert.Equal(expected, result.Error);
    Assert.Empty(result.Entries);
    Assert.False(string.IsNullOrWhiteSpace(result.ErrorDetail));
  }
}
