using System.Text.Json;

namespace Karajob.Web.Vacancies;

public record BookmarkletPage(string Url, string? Title, string? Text);

public static class BookmarkletMessage
{
  public const int MaxTextLength = 50_000;

  public static BookmarkletPage? Parse(JsonElement data, string origin)
  {
    throw new NotImplementedException();
  }
}
