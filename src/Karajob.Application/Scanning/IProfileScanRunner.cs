using Karajob.Domain.Scanning;

namespace Karajob.Application.Scanning;

// Runs the per-profile part of a scan with that profile as the current user.
public interface IProfileScanRunner
{
  Task ScanAsync(Guid userId, ScanBatch batch, ScanTrigger trigger, CancellationToken cancellationToken = default);
}
