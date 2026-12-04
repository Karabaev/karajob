using System.Text;
using Karajob.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Notifications;

public static class ScanDigest
{
  public const int MaxMessageLength = 4096;

  private const string Separator = "\n\n";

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

  private static string RenderCard(DigestCard card, string root, string openLabel, string postingLabel)
  {
    var cardUrl = EscapeAttribute($"{root}/vacancies/{card.VacancyId}");
    var postingUrl = EscapeAttribute(card.Url);
    return $"<b>{EscapeText(card.CompanyName)}</b>\n{EscapeText(card.Title)}\n<a href=\"{cardUrl}\">{openLabel}</a> | <a href=\"{postingUrl}\">{postingLabel}</a>";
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
