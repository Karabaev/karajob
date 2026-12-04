using Microsoft.Extensions.DependencyInjection;

namespace Karajob.Infrastructure.Telegram;

public static class TelegramServiceCollectionExtensions
{
  // A blank token registers the disabled notifier; otherwise the real client and notifier.
  public static IServiceCollection AddKarajobTelegram(this IServiceCollection services, TelegramOptions options)
  {
    throw new NotImplementedException();
  }
}
