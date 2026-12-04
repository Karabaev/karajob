using Karajob.Application.Notifications;
using Microsoft.Extensions.DependencyInjection;

namespace Karajob.Infrastructure.Telegram;

public static class TelegramServiceCollectionExtensions
{
  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

  // A blank token registers the disabled notifier; otherwise the real client and notifier.
  private static readonly TimeSpan ConnectionLifetime = TimeSpan.FromMinutes(5);

  public static IServiceCollection AddKarajobTelegram(this IServiceCollection services, TelegramOptions options)
  {
    services.AddSingleton(options);
    if (string.IsNullOrWhiteSpace(options.BotToken))
    {
      services.AddSingleton<INotifier, NullNotifier>();
      return services;
    }

    services.AddHttpClient<TelegramBotClient>(client =>
    {
      client.Timeout = Timeout;
      client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Karajob/1.0)");
    })
    // The polling service is a singleton and keeps one client for the whole process, so the factory never recycles its handler.
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { PooledConnectionLifetime = ConnectionLifetime })
    // The request URL carries the bot token; the factory's default handlers would log it.
    .RemoveAllLoggers();
    services.AddTransient<INotifier, TelegramNotifier>();
    return services;
  }
}
