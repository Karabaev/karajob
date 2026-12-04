using Karajob.Domain.Scanning;

namespace Karajob.Application.Scanning;

public interface IScanExecutor
{
  Task ExecuteAsync(ScanTrigger trigger, CancellationToken cancellationToken = default);
}
