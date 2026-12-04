using Karajob.Domain.Scanning;

namespace Karajob.Application.Scanning;

// Singleton: a scheduled and a manual scan must never run at the same time.
public class ScanCoordinator(IScanExecutor executor)
{
  public bool IsRunning => throw new NotImplementedException();

  // False when a scan is already running; the caller was not run.
  public Task<bool> TryRunAsync(ScanTrigger trigger, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
