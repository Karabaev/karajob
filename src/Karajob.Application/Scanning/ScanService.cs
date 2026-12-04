using Karajob.Application.Persistence;
using Karajob.Domain.Scanning;
using Microsoft.Extensions.Logging;

namespace Karajob.Application.Scanning;

// Fetches every company board once, then lets each profile take its own matches from the shared result.
public class ScanService(
  IKarajobDbContextFactory dbContextFactory,
  AtsClients atsClients,
  IProfileScanRunner profileScanRunner,
  TimeProvider timeProvider,
  ILogger<ScanService> logger)
{
  public Task RunAsync(ScanTrigger trigger, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
