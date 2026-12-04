using Karajob.Application.Scanning;
using Karajob.Domain.Scanning;

namespace Karajob.Web.Scanning;

public class ScanHostedService(
  ScanCoordinator coordinator,
  ScanOptions options,
  TimeProvider timeProvider,
  ILogger<ScanHostedService> logger) : BackgroundService
{
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    using var timer = new PeriodicTimer(TimeSpan.FromHours(options.IntervalHours), timeProvider);
    while (await timer.WaitForNextTickAsync(stoppingToken))
    {
      try
      {
        if (!await coordinator.TryRunAsync(ScanTrigger.Scheduled, stoppingToken))
        {
          logger.LogInformation("Scheduled scan skipped: a scan is already running");
        }
      }
      catch (Exception exception) when (exception is not OperationCanceledException)
      {
        // A failed scan must not take the tracker down; the next tick tries again.
        logger.LogError(exception, "Scheduled scan failed");
      }
    }
  }
}
