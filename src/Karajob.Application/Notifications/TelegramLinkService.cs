using Karajob.Application.Persistence;
using Karajob.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Notifications;

public class TelegramLinkService(
  IKarajobDbContextFactory dbContextFactory,
  INotifier notifier,
  TelegramBotStatus botStatus,
  TimeProvider timeProvider,
  IStringLocalizer<NotificationMessages> localizer)
{
  public Task<TelegramStatus> GetStatusAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  // Issues a fresh one-time code (the previous one stops working) and returns it in clear text exactly once.
  public Task<TelegramLinkStart> StartLinkAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  public Task UnlinkAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  // Handles one incoming message: "/start <code>" links the profile that issued the code and confirms in the chat; anything else is ignored.
  public Task HandleMessageAsync(long chatId, string? text, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
