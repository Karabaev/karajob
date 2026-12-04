using Karajob.Application.Notifications;

namespace Karajob.Infrastructure.Telegram;

public class TelegramNotifier(TelegramBotClient client) : INotifier
{
  public bool IsEnabled => true;

  public Task SendAsync(long chatId, string text, CancellationToken cancellationToken = default)
  {
    return client.SendMessageAsync(chatId, text, cancellationToken);
  }
}
