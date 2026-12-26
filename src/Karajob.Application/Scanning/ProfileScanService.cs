using Karajob.Application.Common;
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
    var activeTracks = (await db.Tracks.AsNoTracking().OrderBy(t => t.CreatedAt).ThenBy(t => t.Id).ToListAsync(cancellationToken))
      .Where(t => ActiveTracksRule.IsActive(t.Status))
      .ToList();
    // Without keywords every fetched posting would become a card, so an unconfigured track is skipped.
    var tracks = activeTracks.Where(t => t.TitleKeywords.Count > 0).ToList();

    var known = await db.Vacancies.AsNoTracking()
      .Select(v => new { v.Url, v.ExternalProvider, v.ExternalPostingId })
      .ToListAsync(cancellationToken);
    var knownPostings = known
      .Where(v => v.ExternalProvider is not null)
      .Select(v => (v.ExternalProvider!.Value, v.ExternalPostingId!))
      .ToHashSet();

    var now = timeProvider.GetUtcNow().UtcDateTime;
    var roleNames = await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);
    var cards = new NewCards(db, currentUser.UserId, tracks, roleNames, known.Select(v => v.Url).ToHashSet(), now);
    await AddBoardCardsAsync(cards, batch.Boards, knownPostings, cancellationToken);
    await AddFeedCardsAsync(cards, batch.Feeds, cancellationToken);

    var boardsScanned = batch.Boards.Count + batch.Feeds.Count;
    var postingsFound = batch.Boards.Where(b => b.Result.IsSuccess).Sum(b => b.Result.Postings.Count)
      + batch.Feeds.Where(f => f.Result.IsSuccess).Sum(f => f.Result.Entries.Count);
    var run = new ScanRun(currentUser.UserId, trigger, batch.StartedAt, now, boardsScanned, postingsFound, cards.Added.Count);
    foreach (var skipped in activeTracks.Except(tracks))
    {
      run.AddSkippedTrack(skipped.Name);
    }

    foreach (var failed in batch.Boards.Where(b => !b.Result.IsSuccess))
    {
      run.AddError(failed.CompanyName, failed.Board.Provider, $"{failed.Result.Error}: {failed.Result.ErrorDetail}");
    }

    foreach (var failed in batch.Feeds.Where(f => !f.Result.IsSuccess))
    {
      run.AddError(failed.Name, null, $"{failed.Result.Error}: {failed.Result.ErrorDetail}");
    }

    db.ScanRuns.Add(run);
    await db.SaveChangesAsync(cancellationToken);
    await PruneLogAsync(db, cancellationToken);
    await NotifyAsync(db, cards.Added, cancellationToken);
  }

  private async Task AddBoardCardsAsync(
    NewCards cards,
    IReadOnlyList<BoardScan> boards,
    HashSet<(AtsProvider, string)> knownPostings,
    CancellationToken cancellationToken)
  {
    foreach (var scan in boards.Where(b => b.Result.IsSuccess))
    {
      foreach (var posting in scan.Result.Postings)
      {
        if (knownPostings.Contains((scan.Board.Provider, posting.ExternalId))) continue;

        var matched = cards.MatchTracks(posting.Title);
        if (matched.Count == 0) continue;
        if (!cards.TryGetNewUrl(posting.Url, out var url)) continue;

        var description = posting.Description ?? await ReadDescriptionAsync(scan.Board, posting, cancellationToken);
        var vacancy = cards.Create(url, posting.Title, matched, description, posting.PublishedAt);
        vacancy.CompanyId = scan.CompanyId;
        vacancy.SetExternalId(scan.Board.Provider, posting.ExternalId);
        cards.Add(vacancy, scan.CompanyName);
        knownPostings.Add((scan.Board.Provider, posting.ExternalId));
      }
    }
  }

  private async Task AddFeedCardsAsync(NewCards cards, IReadOnlyList<FeedScan> feeds, CancellationToken cancellationToken)
  {
    foreach (var feed in feeds.Where(f => f.Result.IsSuccess))
    {
      foreach (var entry in feed.Result.Entries)
      {
        if (!cards.TryGetNewUrl(entry.Url, out var url)) continue;
        // The feed title filters first, so that pages are read only for postings a track may want.
        if (cards.MatchTracks(entry.Title).Count == 0) continue;

        var page = await ReadPageAsync(entry.Url, cancellationToken);
        var title = BlankToNull(page?.Title) ?? entry.Title;
        var matched = cards.MatchTracks(title);
        if (matched.Count == 0) continue;

        var description = BlankToNull(page?.Description) ?? entry.Description;
        var vacancy = cards.Create(url, title, matched, description, entry.PublishedAt);
        vacancy.JobBoardId = feed.JobBoardId;
        vacancy.WorkFormat = page is { IsRemote: true } ? WorkFormat.Remote : null;
        var companyName = BlankToNull(page?.CompanyName);
        if (companyName is not null)
        {
          vacancy.CompanyId = await MatchOrCreateCompanyAsync(companyName, page!.CompanyWebsite, cancellationToken);
        }

        cards.Add(vacancy, companyName ?? feed.Name);
      }
    }
  }

  // The company comes from a third-party page, so data it cannot be built from leaves the card without a company.
  private async Task<Guid?> MatchOrCreateCompanyAsync(string name, string? website, CancellationToken cancellationToken)
  {
    try
    {
      var company = await companies.MatchOrCreateAsync(new CompanyUpsertInput(name, Website: website), cancellationToken);
      return company.CompanyId;
    }
    catch (ValidationFailedException exception) when (website is not null && exception.Errors.ContainsKey(nameof(CompanyUpsertInput.Website)))
    {
      return await MatchOrCreateCompanyAsync(name, null, cancellationToken);
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
      logger.LogWarning(exception, "Company {Company} of a feed posting was not linked", name);
      return null;
    }
  }

  // One odd third-party page must not cost the profile every card of the run.
  private async Task<JobPostingPage?> ReadPageAsync(string url, CancellationToken cancellationToken)
  {
    try
    {
      return await pageReader.ReadAsync(url, cancellationToken);
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
      logger.LogWarning(exception, "Job page {Url} of a feed posting was not read", url);
      return null;
    }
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

  private static string? BlankToNull(string? value)
  {
    return string.IsNullOrWhiteSpace(value) ? null : value;
  }

  // The cards of one run, deduplicated by URL against the profile's vacancies and each other.
  private class NewCards(
    IKarajobDbContext db,
    Guid userId,
    IReadOnlyList<Track> tracks,
    IReadOnlyDictionary<Guid, string> roleNames,
    HashSet<string> knownUrls,
    DateTime now)
  {
    private readonly List<DigestCard> added = [];

    public IReadOnlyList<DigestCard> Added => added;

    public List<Track> MatchTracks(string title)
    {
      return tracks.Where(t => t.MatchesTitle(title)).ToList();
    }

    // A malformed URL from a board skips that one posting rather than failing the whole scan.
    public bool TryGetNewUrl(string value, out string url)
    {
      try
      {
        url = Normalize.VacancyUrl(value);
      }
      catch (ArgumentException)
      {
        url = string.Empty;
        return false;
      }

      return !knownUrls.Contains(url);
    }

    public Vacancy Create(string url, string title, IReadOnlyList<Track> matched, string? description, DateTime? publishedAt)
    {
      var vacancy = new Vacancy(userId, url, VacancySource.AiScan, now)
      {
        RoleId = matched[0].RoleForTitle(title, roleNames),
        Title = Truncate(title, Vacancy.TitleMaxLength),
        Description = BlankToNull(description),
        PublishedAt = publishedAt,
      };
      foreach (var track in matched)
      {
        vacancy.SetMatch(track.Id, null, null, MatchAuthor.Scanner);
      }

      return vacancy;
    }

    public void Add(Vacancy vacancy, string companyLabel)
    {
      db.Vacancies.Add(vacancy);
      knownUrls.Add(vacancy.Url);
      added.Add(new DigestCard(vacancy.Id, companyLabel, vacancy.Title!, vacancy.Url));
    }

    private static string Truncate(string value, int maxLength)
    {
      var trimmed = value.Trim();
      return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
  }
}
