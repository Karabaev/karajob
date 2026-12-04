using Karajob.Application.Notifications;

namespace Karajob.Tests.Application.Notifications;

internal class FakeNotifier : INotifier
{
  private readonly List<(long ChatId, string Text)> sent = [];

  public bool IsEnabled { get; set; } = true;
  public Exception? ThrowOnSend { get; set; }
  public IReadOnlyList<(long ChatId, string Text)> Sent => sent;

  public Task SendAsync(long chatId, string text, CancellationToken cancellationToken = default)
  {
    if (ThrowOnSend is not null)
    {
      throw ThrowOnSend;
    }

    sent.Add((chatId, text));
    return Task.CompletedTask;
  }
}
