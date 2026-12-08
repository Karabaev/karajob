using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using ReverseMarkdown;

namespace Karajob.Infrastructure.Scanning;

public static class HtmlToMarkdown
{
  // The converter recurses once per nesting level, and a stack overflow ends the process. The HTML comes from third parties.
  private const int MaxDepth = 200;

  private static readonly Regex Tags = new(@"(<[^>]*>\s*)+", RegexOptions.NonBacktracking);

  // The GitHub flavor of ReverseMarkdown 6 passes most HTML through untouched, so the default flavor is used.
  private static readonly Converter Converter = new(new Config
  {
    Tags = { Unknown = Config.UnknownTagsOption.Bypass },
    Formatting = { RemoveComments = true },
    Links = { SmartHref = true },
  });

  public static string? Convert(string? html)
  {
    if (string.IsNullOrWhiteSpace(html)) return null;

    var markdown = (IsTooDeep(html) ? PlainText(html) : Converter.Convert(html)).Trim();
    return markdown.Length == 0 ? null : markdown;
  }

  private static bool IsTooDeep(string html)
  {
    using var document = new HtmlParser().ParseDocument(html);
    var pending = new Stack<(INode Node, int Depth)>();
    pending.Push((document, 0));
    while (pending.TryPop(out var current))
    {
      if (current.Depth > MaxDepth) return true;

      foreach (var child in current.Node.ChildNodes)
      {
        pending.Push((child, current.Depth + 1));
      }
    }

    return false;
  }

  private static string PlainText(string html)
  {
    return WebUtility.HtmlDecode(Tags.Replace(html, "\n"));
  }
}
