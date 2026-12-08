using System.Globalization;
using System.Net;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Karajob.Application.Scanning;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class RssFeedReader(HttpClient http, ILogger<RssFeedReader> logger) : IJobFeedReader
{
  private const int MaxBodyBytes = 5 * 1024 * 1024;

  private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";

  public async Task<JobFeedResult> ReadAsync(string feedUrl, CancellationToken cancellationToken = default)
  {
    using var timeout = HttpBody.TimeoutFor(http, cancellationToken);
    try
    {
      using var response = await http.GetAsync(feedUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
      if (response.StatusCode == HttpStatusCode.NotFound) return Failed(feedUrl, AtsFetchError.NotFound, $"404 from {feedUrl}");
      if (!response.IsSuccessStatusCode) return Failed(feedUrl, AtsFetchError.HttpError, $"{(int)response.StatusCode} from {feedUrl}");

      using var body = await HttpBody.ReadAsync(response, MaxBodyBytes + 1, timeout.Token);
      if (body.Length > MaxBodyBytes) return Failed(feedUrl, AtsFetchError.InvalidResponse, $"Feed over {MaxBodyBytes} bytes at {feedUrl}");

      var root = Load(body).Root!;
      if (root.Name == "rss") return JobFeedResult.Ok(RssEntries(root));
      if (root.Name == Atom + "feed") return JobFeedResult.Ok(AtomEntries(root));

      return Failed(feedUrl, AtsFetchError.InvalidResponse, $"Neither RSS nor Atom at {feedUrl}: root element {root.Name.LocalName}");
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      return Failed(feedUrl, AtsFetchError.Timeout, $"Timed out on {feedUrl}");
    }
    catch (Exception ex) when (ex is HttpRequestException or IOException)
    {
      return Failed(feedUrl, AtsFetchError.HttpError, ex.Message);
    }
    catch (XmlException ex)
    {
      return Failed(feedUrl, AtsFetchError.InvalidResponse, ex.Message);
    }
  }

  private JobFeedResult Failed(string feedUrl, AtsFetchError error, string detail)
  {
    logger.LogWarning("Feed {Url} not scanned: {Error} {Detail}", feedUrl, error, detail);
    return JobFeedResult.Failed(error, detail);
  }

  private static XDocument Load(Stream body)
  {
    using var reader = XmlReader.Create(body, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
    return XDocument.Load(reader);
  }

  private static List<JobFeedEntry> RssEntries(XElement root)
  {
    return root.Elements("channel").Elements("item")
      .Select(item => Entry(
        item.Element("title")?.Value,
        item.Element("link")?.Value,
        Markdown(item.Element("description")),
        ParseDate(item.Element("pubDate")?.Value)))
      .OfType<JobFeedEntry>()
      .ToList();
  }

  private static List<JobFeedEntry> AtomEntries(XElement root)
  {
    return root.Elements(Atom + "entry")
      .Select(entry => Entry(
        entry.Element(Atom + "title")?.Value,
        entry.Elements(Atom + "link").FirstOrDefault(l => l.Attribute("rel")?.Value is null or "alternate")?.Attribute("href")?.Value,
        Markdown(entry.Element(Atom + "summary")) ?? Markdown(entry.Element(Atom + "content")),
        ParseDate(entry.Element(Atom + "published")?.Value) ?? ParseDate(entry.Element(Atom + "updated")?.Value)))
      .OfType<JobFeedEntry>()
      .ToList();
  }

  // Entries without a title or a web link cannot become a vacancy, so they are skipped.
  private static JobFeedEntry? Entry(string? title, string? link, string? description, DateTime? publishedAt)
  {
    if (string.IsNullOrWhiteSpace(title) || !IsWebLink(link?.Trim())) return null;

    return new JobFeedEntry(title.Trim(), link!.Trim(), description, publishedAt);
  }

  private static bool IsWebLink(string? link)
  {
    return Uri.TryCreate(link, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
  }

  private static string? Markdown(XElement? element)
  {
    if (element is null) return null;

    // Atom allows inline XHTML, where the markup is child nodes rather than escaped text.
    return HtmlToMarkdown.Convert(element.HasElements ? string.Concat(element.Nodes()) : element.Value);
  }

  private static DateTime? ParseDate(string? value)
  {
    return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
      ? date.UtcDateTime
      : null;
  }

  // Feeds declare legacy charsets such as windows-1251, which .NET resolves only through the code pages provider.
  static RssFeedReader()
  {
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
  }
}
