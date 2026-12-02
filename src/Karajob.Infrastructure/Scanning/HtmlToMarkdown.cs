using ReverseMarkdown;

namespace Karajob.Infrastructure.Scanning;

public static class HtmlToMarkdown
{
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

    var markdown = Converter.Convert(html).Trim();
    return markdown.Length == 0 ? null : markdown;
  }
}
