using Karajob.Application.Notifications;
using Karajob.Infrastructure.Telegram;

namespace Karajob.Web.Telegram;

// Long polling needs no public address, so a home server behind NAT works. Any failure ends in Failed status plus a retry, never in a crashed host.
public class TelegramPollingService(
  TelegramBotClient client,
  TelegramBotStatus status,
  IServiceScopeFactory scopeFactory,
  TimeProvider timeProvider,
  ILogger<TelegramPollingService> logger) : BackgroundService
{
  private const int PollTimeoutSeconds = 30;
  private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    long? offset = null;
    var connected = false;
    while (!stoppingToken.IsCancellationRequested)
    {
      try
      {
        if (!connected)
        {
          var me = await client.GetMeAsync(stoppingToken);
          status.MarkActive(me.Username, me.Name);
          connected = true;
        }

        var updates = await client.GetUpdatesAsync(offset, PollTimeoutSeconds, stoppingToken);
        foreach (var update in updates)
        {
          offset = update.UpdateId + 1;
          await HandleAsync(update, stoppingToken);
        }
      }
      catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
      {
        return;
      }
      catch (Exception exception)
      {
        connected = false;
        status.MarkFailed(exception.Message);
        logger.LogWarning(exception, "Telegram polling failed, retrying in {Delay}", RetryDelay);
        await DelayAsync(stoppingToken);
      }
    }
  }

  private async Task HandleAsync(TelegramUpdate update, CancellationToken cancellationToken)
  {
    if (update.ChatId is null || update.Text is null) return;

    try
    {
      await using var scope = scopeFactory.CreateAsyncScope();
      var service = scope.ServiceProvider.GetRequiredService<TelegramLinkService>();
      await service.HandleMessageAsync(update.ChatId.Value, update.Text, cancellationToken);
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
      logger.LogError(exception, "Failed to handle Telegram update {UpdateId}", update.UpdateId);
    }
  }

  private async Task DelayAsync(CancellationToken cancellationToken)
  {
    try
    {
      await Task.Delay(RetryDelay, timeProvider, cancellationToken);
    }
    catch (OperationCanceledException)
    {
    }
  }
}
