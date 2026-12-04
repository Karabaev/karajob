using Karajob.Domain.Scanning;

namespace Karajob.Application.Scanning;

// Singleton: a scheduled and a manual scan must never run at the same time.
public class ScanCoordinator(IScanExecutor executor)
{
  private readonly SemaphoreSlim gate = new(1, 1);

  public bool IsRunning => gate.CurrentCount == 0;

  // False when a scan is already running; the caller was not run.
  public async Task<bool> TryRunAsync(ScanTrigger trigger, CancellationToken cancellationToken = default)
  {
    if (!await gate.WaitAsync(0, cancellationToken)) return false;

    try
    {
      await executor.ExecuteAsync(trigger, cancellationToken);
      return true;
    }
    finally
    {
      gate.Release();
    }
  }
}
