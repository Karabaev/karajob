using Karajob.Application.Persistence;

namespace Karajob.Application.Scanning;

public class ScanLogService(IKarajobDbContextFactory dbContextFactory)
{
  // Newest first, current profile only.
  public Task<IReadOnlyList<ScanRunItem>> ListRecentAsync(int count, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
