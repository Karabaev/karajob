using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Karajob.Application.Scanning;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class JsonLdJobPostingReader(HttpClient http, ILogger<JsonLdJobPostingReader> logger) : IJobPostingPageReader
{
  private const int MaxBodyBytes = 2 * 1024 * 1024;

  // Some frameworks write the "+" of the media type as a character reference. NonBacktracking keeps hostile pages linear.
  private static readonly Regex JsonLdScript = new(
    @"<script\b[^>]*\btype\s*=\s*[""']?application/ld(?:\+|&#x2B;|&#43;)json[^>]*>(.*?)</script\s*>",
    RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.NonBacktracking);

  public async Task<JobPostingPage?> ReadAsync(string url, CancellationToken cancellationToken = default)
  {
    using var timeout = HttpBody.TimeoutFor(http, cancellationToken);
    try
    {
      using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
      if (!response.IsSuccessStatusCode)
      {
        logger.LogInformation("Job posting not read from {Url}: status {Status}", url, (int)response.StatusCode);
        return null;
      }

      using var body = await HttpBody.ReadAsync(response, MaxBodyBytes, timeout.Token);
      var charset = response.Content.Headers.ContentType?.CharSet?.Trim('"');
      var encoding = string.IsNullOrEmpty(charset) ? Encoding.UTF8 : Encoding.GetEncoding(charset);
      return Parse(encoding.GetString(body.ToArray()));
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      logger.LogInformation("Job posting not read from {Url}: request timed out", url);
      return null;
    }
    catch (Exception ex) when (ex is HttpRequestException or ArgumentException or DecoderFallbackException or IOException)
    {
      logger.LogInformation("Job posting not read from {Url}: {Reason}", url, ex.Message);
      return null;
    }
  }

  private static JobPostingPage? Parse(string html)
  {
    foreach (Match script in JsonLdScript.Matches(html))
    {
      var page = ParseBlock(script.Groups[1].Value);
      if (page is not null) return page;
    }

    return null;
  }

  private static JobPostingPage? ParseBlock(string json)
  {
    try
    {
      using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true });
      return FindPosting(document.RootElement) is { } posting ? ToPage(posting) : null;
    }
    catch (JsonException)
    {
      return null;
    }
  }

  private static JsonElement? FindPosting(JsonElement element)
  {
    if (element.ValueKind == JsonValueKind.Array)
    {
      return element.EnumerateArray().Select(FindPosting).FirstOrDefault(p => p is not null);
    }

    if (element.ValueKind != JsonValueKind.Object) return null;
    if (Contains(Property(element, "@type"), "JobPosting")) return element;

    return Property(element, "@graph") is { } graph ? FindPosting(graph) : null;
  }

  private static JobPostingPage ToPage(JsonElement posting)
  {
    var organization = First(Property(posting, "hiringOrganization"));
    var name = organization?.ValueKind == JsonValueKind.String ? Text(organization) : Text(Property(organization, "name"));
    var website = Text(Property(organization, "sameAs")) ?? Text(Property(organization, "url"));

    return new JobPostingPage(
      Decode(Text(Property(posting, "title"))),
      Decode(name),
      website,
      Description(Text(Property(posting, "description"))),
      Contains(Property(posting, "jobLocationType"), "TELECOMMUTE"));
  }

  private static string? Description(string? html)
  {
    // A description without any tag is entity-escaped HTML; with tags, its entities belong to the text.
    return HtmlToMarkdown.Convert(html?.Contains('<') == false ? WebUtility.HtmlDecode(html) : html);
  }

  private static string? Decode(string? text)
  {
    return WebUtility.HtmlDecode(text);
  }

  private static JsonElement? Property(JsonElement? element, string name)
  {
    return element is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(name, out var property) ? property : null;
  }

  private static JsonElement? First(JsonElement? element)
  {
    if (element is not { ValueKind: JsonValueKind.Array } array) return element;

    return array.GetArrayLength() > 0 ? array[0] : null;
  }

  private static string? Text(JsonElement? element)
  {
    if (First(element) is not { ValueKind: JsonValueKind.String } value) return null;

    var text = value.GetString()!.Trim();
    return text.Length == 0 ? null : text;
  }

  private static bool Contains(JsonElement? element, string expected)
  {
    if (element is { ValueKind: JsonValueKind.Array } array) return array.EnumerateArray().Any(item => Contains(item, expected));

    return string.Equals(Text(element), expected, StringComparison.OrdinalIgnoreCase);
  }
}
