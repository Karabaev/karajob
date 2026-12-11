using System.Net;
using System.Text.RegularExpressions;

namespace Karajob.Infrastructure.Companies;

public static partial class SiteIconParser
{
  private const int MaxIconUrlLength = 2048;
  // A page full of unclosed tags makes the scan quadratic, and the HTTP timeout does not cover parsing.
  private const int RegexTimeoutMilliseconds = 1000;

  /// <summary>Returns the absolute address of the icon the page declares, or null.</summary>
  public static string? Parse(string html, Uri pageUri)
  {
    var links = LinkTagRegex().Matches(CommentRegex().Replace(html, ""))
      .Select(tag => Attributes(tag.Value))
      .ToList();

    return FindIcon(links, "icon", pageUri) ?? FindIcon(links, "apple-touch-icon", pageUri);
  }

  private static string? FindIcon(List<Dictionary<string, string>> links, string relation, Uri pageUri)
  {
    foreach (var link in links)
    {
      if (!link.TryGetValue("rel", out var rel) || !link.TryGetValue("href", out var href)) continue;
      if (!rel.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Contains(relation, StringComparer.OrdinalIgnoreCase)) continue;
      if (string.IsNullOrWhiteSpace(href) || !Uri.TryCreate(pageUri, href.Trim(), out var icon)) continue;
      if (icon.Scheme != Uri.UriSchemeHttp && icon.Scheme != Uri.UriSchemeHttps) continue;

      if (icon.AbsoluteUri.Length > MaxIconUrlLength) continue;

      return icon.AbsoluteUri;
    }

    return null;
  }

  private static Dictionary<string, string> Attributes(string tag)
  {
    var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    // The first five characters are "<link" itself.
    foreach (Match match in AttributeRegex().Matches(tag[5..]))
    {
      attributes.TryAdd(match.Groups["name"].Value, WebUtility.HtmlDecode(match.Groups["value"].Value));
    }

    return attributes;
  }

  [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline, RegexTimeoutMilliseconds)]
  private static partial Regex CommentRegex();

  [GeneratedRegex(@"<link\b(?:[^>""']|""[^""]*""|'[^']*')*>", RegexOptions.IgnoreCase, RegexTimeoutMilliseconds)]
  private static partial Regex LinkTagRegex();

  [GeneratedRegex(@"(?<name>[^\s""'=<>/]+)(?:\s*=\s*(?:""(?<value>[^""]*)""|'(?<value>[^']*)'|(?<value>[^\s""'>]+)))?", RegexOptions.None, RegexTimeoutMilliseconds)]
  private static partial Regex AttributeRegex();
}
