using Karajob.Application.Companies;
using Karajob.Application.Notifications;
using Karajob.Application.Persistence;
using Karajob.Application.Resources;
using Karajob.Application.Users;
using Karajob.Domain.Companies;
using Karajob.Domain.Normalization;
using Karajob.Domain.Scanning;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;

namespace Karajob.Application.Scanning;

// Scoped to one profile: ICurrentUser and the DbContext user filter must belong to the profile being scanned.
public class ProfileScanService(
  IKarajobDbContextFactory dbContextFactory,
  ICurrentUser currentUser,
  IEnumerable<IAtsDescriptionReader> descriptionReaders,
  IJobPostingPageReader pageReader,
  CompanyUpsertService companies,
  TimeProvider timeProvider,
  INotifier notifier,
  NotificationOptions notificationOptions,
  IStringLocalizer<NotificationMessages> notificationLocalizer,
  ILogger<ProfileScanService> logger)
{
  public const int LogRetention = 50;

  public async Task ApplyAsync(ScanBatch batch, ScanTrigger trigger, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var tracks = (await db.Tracks.AsNoTracking().OrderBy(t => t.CreatedAt).ThenBy(t => t.Id).ToListAsync(cancellationToken))
      .Where(t => ActiveTracksRule.IsActive(t.Status) && t.TitleKeywords.Count > 0)
      .ToList();

    var known = await db.Vacancies.AsNoTracking()
      .Select(v => new { v.Url, v.ExternalProvider, v.ExternalPostingId })
      .ToListAsync(cancellationToken);
    var knownUrls = known.Select(v => v.Url).ToHashSet();
    var knownPostings = known
      .Where(v => v.ExternalProvider is not null)
      .Select(v => (v.ExternalProvider!.Value, v.ExternalPostingId!))
      .ToHashSet();

    var now = timeProvider.GetUtcNow().UtcDateTime;
    var postingsFound = batch.Boards.Where(b => b.Result.IsSuccess).Sum(b => b.Result.Postings.Count);
    var cardsAdded = 0;
    var digestCards = new List<DigestCard>();
    foreach (var scan in batch.Boards.Where(b => b.Result.IsSuccess))
    {
      foreach (var posting in scan.Result.Postings)
      {
        if (knownPostings.Contains((scan.Board.Provider, posting.ExternalId))) continue;

        var matched = tracks.Where(t => t.MatchesTitle(posting.Title)).ToList();
        if (matched.Count == 0) continue;
        if (!TryNormalizeUrl(posting.Url, out var url) || knownUrls.Contains(url)) continue;

        var description = posting.Description ?? await ReadDescriptionAsync(scan.Board, posting, cancellationToken);
        var vacancy = new Vacancy(currentUser.UserId, url, VacancySource.AiScan, now)
        {
          CompanyId = scan.CompanyId,
          RoleId = matched[0].RoleId,
          Title = Truncate(posting.Title, Vacancy.TitleMaxLength),
          Description = string.IsNullOrWhiteSpace(description) ? null : description,
          PublishedAt = posting.PublishedAt,
        };
        vacancy.SetExternalId(scan.Board.Provider, posting.ExternalId);
        foreach (var track in matched)
        {
          vacancy.SetMatch(track.Id, null, null, MatchAuthor.Scanner);
        }

        db.Vacancies.Add(vacancy);
        knownUrls.Add(url);
        knownPostings.Add((scan.Board.Provider, posting.ExternalId));
        cardsAdded++;
        digestCards.Add(new DigestCard(vacancy.Id, scan.CompanyName, vacancy.Title!, url));
      }
    }

    var run = new ScanRun(currentUser.UserId, trigger, batch.StartedAt, now, batch.Boards.Count, postingsFound, cardsAdded);
    foreach (var failed in batch.Boards.Where(b => !b.Result.IsSuccess))
    {
      run.AddError(failed.CompanyName, failed.Board.Provider, $"{failed.Result.Error}: {failed.Result.ErrorDetail}");
    }

    db.ScanRuns.Add(run);
    await db.SaveChangesAsync(cancellationToken);
    await PruneLogAsync(db, cancellationToken);
    await NotifyAsync(db, digestCards, cancellationToken);
  }

  // The cards are already saved, so a failing notifier must never fail the scan.
  private async Task NotifyAsync(IKarajobDbContext db, IReadOnlyList<DigestCard> cards, CancellationToken cancellationToken)
  {
    if (cards.Count == 0 || !notifier.IsEnabled) return;

    try
    {
      var chatId = await db.Users.AsNoTracking()
        .Where(u => u.Id == currentUser.UserId)
        .Select(u => u.TelegramChatId)
        .SingleAsync(cancellationToken);
      if (chatId is null) return;

      foreach (var message in ScanDigest.Build(cards, notificationOptions.BaseUrl, notificationLocalizer))
      {
        await notifier.SendAsync(chatId.Value, message, cancellationToken);
      }
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
      logger.LogError(exception, "Failed to send the scan digest for profile {UserId}", currentUser.UserId);
    }
  }

  private async Task<string?> ReadDescriptionAsync(AtsBoard board, AtsPosting posting, CancellationToken cancellationToken)
  {
    var reader = descriptionReaders.FirstOrDefault(r => r.Provider == board.Provider);
    return reader is null ? null : await reader.FetchDescriptionAsync(board, posting.ExternalId, cancellationToken);
  }

  private static async Task PruneLogAsync(IKarajobDbContext db, CancellationToken cancellationToken)
  {
    var stale = await db.ScanRuns.AsNoTracking()
      .OrderByDescending(r => r.StartedAt)
      .ThenByDescending(r => r.Id)
      .Skip(LogRetention)
      .Select(r => r.Id)
      .ToListAsync(cancellationToken);
    if (stale.Count == 0) return;

    await db.ScanRuns.Where(r => stale.Contains(r.Id)).ExecuteDeleteAsync(cancellationToken);
  }

  // A malformed URL from a board skips that one posting rather than failing the whole scan.
  private static bool TryNormalizeUrl(string value, out string url)
  {
    try
    {
      url = Normalize.VacancyUrl(value);
      return true;
    }
    catch (ArgumentException)
    {
      url = string.Empty;
      return false;
    }
  }

  private static string Truncate(string value, int maxLength)
  {
    var trimmed = value.Trim();
    return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
  }
}
