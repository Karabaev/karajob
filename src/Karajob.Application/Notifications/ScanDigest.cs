using System.Text;
using Karajob.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Notifications;

public static class ScanDigest
{
  public const int MaxMessageLength = 4096;

  private const string Separator = "\n\n";
  private const int MaxCompanyLength = 100;
  private const int MaxTitleLength = 200;
  private const int MaxCardLength = 3000;

  // One entry per Telegram message: split on card boundaries so no message exceeds MaxMessageLength.
  public static IReadOnlyList<string> Build(IReadOnlyList<DigestCard> cards, string baseUrl, IStringLocalizer<NotificationMessages> localizer)
  {
    if (cards.Count == 0) return [];

    var root = baseUrl.TrimEnd('/');
    var messages = new List<string>();
    var current = new StringBuilder($"<b>{EscapeText(string.Format(localizer["Digest.Header"], cards.Count))}</b>");
    var openLabel = EscapeText(localizer["Digest.OpenInKarajob"]);
    var postingLabel = EscapeText(localizer["Digest.Posting"]);
    foreach (var card in cards)
    {
      var block = RenderCard(card, root, openLabel, postingLabel);
      if (current.Length > 0 && current.Length + Separator.Length + block.Length > MaxMessageLength)
      {
        messages.Add(current.ToString());
        current.Clear();
      }

      if (current.Length > 0)
      {
        current.Append(Separator);
      }

      current.Append(block);
    }

    messages.Add(current.ToString());
    return messages;
  }

  // Free text and URLs come from third-party boards. Long names are cut, and a posting link too long to fit is dropped:
  // Telegram rejects a whole message over the limit, which would lose every other card of the digest.
  private static string RenderCard(DigestCard card, string root, string openLabel, string postingLabel)
  {
    var cardUrl = EscapeAttribute($"{root}/vacancies/{card.VacancyId}");
    var head = $"<b>{EscapeText(Truncate(card.CompanyName, MaxCompanyLength))}</b>\n{EscapeText(Truncate(card.Title, MaxTitleLength))}\n<a href=\"{cardUrl}\">{openLabel}</a>";
    var withPosting = $"{head} | <a href=\"{EscapeAttribute(card.Url)}\">{postingLabel}</a>";
    return withPosting.Length <= MaxCardLength ? withPosting : head;
  }

  private static string Truncate(string value, int maxLength)
  {
    return value.Length <= maxLength ? value : value[..(maxLength - 1)] + "…";
  }

  private static string EscapeText(string value)
  {
    return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
  }

  private static string EscapeAttribute(string value)
  {
    return EscapeText(value).Replace("\"", "&quot;");
  }
}
