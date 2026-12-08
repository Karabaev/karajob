using Karajob.Application.Persistence;
using Karajob.Domain.Companies;
using Karajob.Domain.Scanning;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Karajob.Application.Scanning;

// Fetches every company board and job board feed once, then lets each profile take its own matches from the shared result.
public class ScanService(
  IKarajobDbContextFactory dbContextFactory,
  AtsClients atsClients,
  IJobFeedReader feedReader,
  IProfileScanRunner profileScanRunner,
  TimeProvider timeProvider,
  ILogger<ScanService> logger)
{
  public async Task<bool> IsDueAsync(TimeSpan interval, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var last = await db.ScanRuns.IgnoreQueryFilters().AsNoTracking()
      .OrderByDescending(r => r.StartedAt)
      .Select(r => (DateTime?)r.StartedAt)
      .FirstOrDefaultAsync(cancellationToken);
    return last is null || timeProvider.GetUtcNow().UtcDateTime - last.Value >= interval;
  }

  public async Task RunAsync(ScanTrigger trigger, CancellationToken cancellationToken = default)
  {
    var startedAt = timeProvider.GetUtcNow().UtcDateTime;
    List<(Guid Id, string Name, AtsBoard Board)> companies;
    List<(Guid Id, string Name, string FeedUrl)> jobBoards;
    List<Guid> userIds;
    await using (var db = await dbContextFactory.CreateDbContextAsync(cancellationToken))
    {
      companies = (await db.Companies.AsNoTracking().Where(c => c.AtsProvider != null).ToListAsync(cancellationToken))
        .Select(c => (c.Id, c.Name, Board: c.AtsBoard!))
        .ToList();
      jobBoards = (await db.JobBoards.AsNoTracking().Where(b => b.FeedUrl != null).ToListAsync(cancellationToken))
        .Select(b => (b.Id, b.Name, FeedUrl: b.FeedUrl!))
        .ToList();
      userIds = await db.Users.AsNoTracking().Select(u => u.Id).ToListAsync(cancellationToken);
    }

    var boards = new List<BoardScan>();
    foreach (var (id, name, board) in companies)
    {
      var result = await FetchAsync(board, cancellationToken);
      if (!result.IsSuccess)
      {
        logger.LogWarning("Scan of {Company} ({Provider}) failed: {Error} {Detail}", name, board.Provider, result.Error, result.ErrorDetail);
      }

      boards.Add(new BoardScan(id, name, board, result));
    }

    var feeds = new List<FeedScan>();
    foreach (var (id, name, feedUrl) in jobBoards)
    {
      var result = await ReadFeedAsync(feedUrl, cancellationToken);
      if (!result.IsSuccess)
      {
        logger.LogWarning("Scan of the {JobBoard} feed failed: {Error} {Detail}", name, result.Error, result.ErrorDetail);
      }

      feeds.Add(new FeedScan(id, name, result));
    }

    var batch = new ScanBatch(startedAt, boards, feeds);
    foreach (var userId in userIds)
    {
      try
      {
        await profileScanRunner.ScanAsync(userId, batch, trigger, cancellationToken);
      }
      catch (Exception exception) when (exception is not OperationCanceledException)
      {
        // One profile's failure must not stop the others from getting their cards.
        logger.LogError(exception, "Scan of profile {UserId} failed", userId);
      }
    }
  }

  // A client bug or a bad payload on one board must not stop every other board and every profile.
  private async Task<AtsBoardResult> FetchAsync(AtsBoard board, CancellationToken cancellationToken)
  {
    try
    {
      return await atsClients.For(board.Provider).FetchPostingsAsync(board, cancellationToken);
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
      return AtsBoardResult.Failed(AtsFetchError.InvalidResponse, exception.Message);
    }
  }

  private async Task<JobFeedResult> ReadFeedAsync(string feedUrl, CancellationToken cancellationToken)
  {
    try
    {
      return await feedReader.ReadAsync(feedUrl, cancellationToken);
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
      return JobFeedResult.Failed(AtsFetchError.InvalidResponse, exception.Message);
    }
  }
}
