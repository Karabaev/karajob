using Karajob.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Notifications;

public static class ScanDigest
{
  public const int MaxMessageLength = 4096;

  // One entry per Telegram message: split on card boundaries so no message exceeds MaxMessageLength.
  public static IReadOnlyList<string> Build(IReadOnlyList<DigestCard> cards, string baseUrl, IStringLocalizer<NotificationMessages> localizer)
  {
    throw new NotImplementedException();
  }
}
