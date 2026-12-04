namespace Karajob.Application.Notifications;

// Text is Telegram HTML; Infrastructure owns the transport.
public interface INotifier
{
  bool IsEnabled { get; }

  Task SendAsync(long chatId, string text, CancellationToken cancellationToken = default);
}
