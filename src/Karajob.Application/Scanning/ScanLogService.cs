using Karajob.Application.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Application.Scanning;

public class ScanLogService(IKarajobDbContextFactory dbContextFactory)
{
  // Newest first, current profile only.
  public async Task<IReadOnlyList<ScanRunItem>> ListRecentAsync(int count, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var runs = await db.ScanRuns.AsNoTracking()
      .Include(r => r.Errors)
      .OrderByDescending(r => r.StartedAt)
      .ThenByDescending(r => r.Id)
      .Take(count)
      .ToListAsync(cancellationToken);

    return runs
      .Select(r => new ScanRunItem(
        r.Id,
        r.Trigger,
        r.StartedAt,
        r.FinishedAt,
        r.BoardsScanned,
        r.PostingsFound,
        r.CardsAdded,
        r.Errors.Select(e => new ScanErrorItem(e.CompanyName, e.Provider, e.Message)).ToList()))
      .ToList();
  }
}
