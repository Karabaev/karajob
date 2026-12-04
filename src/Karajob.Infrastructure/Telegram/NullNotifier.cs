using Karajob.Application.Notifications;

namespace Karajob.Infrastructure.Telegram;

public class NullNotifier : INotifier
{
  public bool IsEnabled => false;

  public Task SendAsync(long chatId, string text, CancellationToken cancellationToken = default)
  {
    throw new InvalidOperationException("Notifications are disabled: no Telegram bot token is configured.");
  }
}
