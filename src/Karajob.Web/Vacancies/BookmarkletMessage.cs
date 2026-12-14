using System.Text.Json;

namespace Karajob.Web.Vacancies;

public record BookmarkletPage(string Url, string? Title, string? Text);

public static class BookmarkletMessage
{
  public const string PageType = "karajob:page";
  public const string ReadyType = "karajob:ready";
  public const int MaxTextLength = 50_000;

  // The message comes from a script running on a third-party page, so nothing in it is trusted.
  public static BookmarkletPage? Parse(JsonElement data, string origin)
  {
    if (data.ValueKind != JsonValueKind.Object
      || !TryReadString(data, "type", out var type) || type != PageType
      || !TryReadString(data, "url", out var url)
      || !TryReadString(data, "title", out var title)
      || !TryReadString(data, "text", out var text))
    {
      return null;
    }

    if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
      || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
      || !string.Equals(uri.GetLeftPart(UriPartial.Authority), origin, StringComparison.OrdinalIgnoreCase))
    {
      return null;
    }

    return new BookmarkletPage(url!, string.IsNullOrWhiteSpace(title) ? null : title.Trim(), CleanText(text));
  }

  // An absent or null property is allowed; any other non-string value is not.
  private static bool TryReadString(JsonElement data, string name, out string? value)
  {
    value = null;
    if (!data.TryGetProperty(name, out var property) || property.ValueKind == JsonValueKind.Null) return true;
    if (property.ValueKind != JsonValueKind.String) return false;

    try
    {
      value = property.GetString();
      return true;
    }
    catch (InvalidOperationException)
    {
      // JavaScript strings may hold half of a surrogate pair, which has no .NET representation here.
      return false;
    }
  }

  // The description is Markdown, where single line breaks collapse, so every line becomes a paragraph.
  private static string? CleanText(string? text)
  {
    if (text is null) return null;

    if (text.Length > MaxTextLength)
    {
      var length = char.IsHighSurrogate(text[MaxTextLength - 1]) ? MaxTextLength - 1 : MaxTextLength;
      text = text[..length];
    }

    var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    return lines.Length == 0 ? null : string.Join("\n\n", lines);
  }
}
