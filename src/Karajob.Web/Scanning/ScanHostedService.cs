using Karajob.Application.Scanning;
using Karajob.Domain.Scanning;

namespace Karajob.Web.Scanning;

// Checks hourly against the newest logged run rather than sleeping the whole interval, so container restarts never postpone a scan.
public class ScanHostedService(
  ScanCoordinator coordinator,
  IServiceScopeFactory scopeFactory,
  ScanOptions options,
  TimeProvider timeProvider,
  ILogger<ScanHostedService> logger) : BackgroundService
{
  private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    using var timer = new PeriodicTimer(CheckInterval, timeProvider);
    do
    {
      try
      {
        if (await IsDueAsync(stoppingToken))
        {
          await coordinator.TryRunAsync(ScanTrigger.Scheduled, stoppingToken);
        }
      }
      catch (Exception exception) when (exception is not OperationCanceledException)
      {
        // A failed scan must not take the tracker down; the next check tries again.
        logger.LogError(exception, "Scheduled scan failed");
      }
    }
    while (await timer.WaitForNextTickAsync(stoppingToken));
  }

  private async Task<bool> IsDueAsync(CancellationToken cancellationToken)
  {
    await using var scope = scopeFactory.CreateAsyncScope();
    return await scope.ServiceProvider.GetRequiredService<ScanService>()
      .IsDueAsync(TimeSpan.FromHours(options.IntervalHours), cancellationToken);
  }
}
