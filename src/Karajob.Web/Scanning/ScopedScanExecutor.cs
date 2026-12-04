using Karajob.Application.Scanning;
using Karajob.Domain.Scanning;

namespace Karajob.Web.Scanning;

// ScanCoordinator is a singleton while ScanService depends on scoped persistence, so every run gets a fresh scope.
public class ScopedScanExecutor(IServiceScopeFactory scopeFactory) : IScanExecutor
{
  public async Task ExecuteAsync(ScanTrigger trigger, CancellationToken cancellationToken = default)
  {
    await using var scope = scopeFactory.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<ScanService>().RunAsync(trigger, cancellationToken);
  }
}
