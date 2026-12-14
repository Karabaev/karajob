using Karajob.Application.Common;
using Karajob.Application.Persistence;
using Karajob.Application.Resources;
using Karajob.Application.Vacancies;
using Karajob.Domain.JobBoards;
using Karajob.Domain.Normalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.JobBoards;

public class JobBoardService(
  IKarajobDbContextFactory dbContextFactory,
  IPageTitleReader titleReader,
  IStringLocalizer<JobBoardMessages> localizer)
{
  public async Task<string?> FetchNameAsync(string url, CancellationToken cancellationToken = default)
  {
    string normalized;
    try
    {
      normalized = Normalize.WebUrl(url);
    }
    catch (ArgumentException)
    {
      throw new ValidationFailedException(new Dictionary<string, string>
      {
        [nameof(JobBoardInput.Url)] = localizer["Error.UrlInvalid"],
      });
    }

    var title = await titleReader.ReadTitleAsync(normalized, cancellationToken);
    return string.IsNullOrWhiteSpace(title) ? null : title.Trim();
  }

  public async Task<IReadOnlyList<JobBoardListItem>> ListAsync(string? query, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    // SQLite LIKE does not fold case for Cyrillic, so the filter runs in memory.
    var boards = await db.JobBoards.AsNoTracking().ToListAsync(cancellationToken);
    var term = query?.Trim();
    if (!string.IsNullOrEmpty(term))
    {
      boards = boards.Where(b => Matches(b, term)).ToList();
    }

    var counts = await CountVacanciesAsync(db, cancellationToken);
    return boards
      .OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase)
      .Select(b => ToItem(b, counts.GetValueOrDefault(b.Id)))
      .ToList();
  }

  public async Task<JobBoardListItem?> FindAsync(Guid id, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var board = await db.JobBoards.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
    if (board is null) return null;

    var counts = await CountVacanciesAsync(db, cancellationToken);
    return ToItem(board, counts.GetValueOrDefault(id));
  }

  public async Task<JobBoardListItem> CreateAsync(JobBoardInput input, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var normalized = await ValidateAsync(db, input, Guid.Empty, cancellationToken);

    var board = new JobBoard(normalized.Name, normalized.Url)
    {
      Description = normalized.Description,
      RequiresPaidSubscription = input.RequiresPaidSubscription,
    };
    board.SetFeedUrl(normalized.FeedUrl);
    db.JobBoards.Add(board);
    await db.SaveChangesAsync(cancellationToken);
    return ToItem(board);
  }

  public async Task<JobBoardListItem> UpdateAsync(Guid id, JobBoardInput input, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var board = await FindBoardAsync(db, id, cancellationToken);
    var normalized = await ValidateAsync(db, input, id, cancellationToken);

    board.Rename(normalized.Name);
    board.SetUrl(normalized.Url);
    board.Description = normalized.Description;
    board.RequiresPaidSubscription = input.RequiresPaidSubscription;
    board.SetFeedUrl(normalized.FeedUrl);
    await db.SaveChangesAsync(cancellationToken);
    var counts = await CountVacanciesAsync(db, cancellationToken);
    return ToItem(board, counts.GetValueOrDefault(id));
  }

  public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var board = await FindBoardAsync(db, id, cancellationToken);

    if (await db.Vacancies.IgnoreQueryFilters().AnyAsync(v => v.JobBoardId == id, cancellationToken))
    {
      throw new ValidationFailedException(new Dictionary<string, string> { [string.Empty] = localizer["Error.HasVacancies"] });
    }

    db.JobBoards.Remove(board);
    await db.SaveChangesAsync(cancellationToken);
  }

  private async Task<NormalizedJobBoard> ValidateAsync(
    IKarajobDbContext db,
    JobBoardInput input,
    Guid excludedId,
    CancellationToken cancellationToken)
  {
    var errors = new Dictionary<string, string>();

    var name = string.IsNullOrWhiteSpace(input.Name) ? null : input.Name.Trim();
    if (name is null)
    {
      errors[nameof(JobBoardInput.Name)] = localizer["Error.NameRequired"];
    }
    else
    {
      var normalizedName = Normalize.Alias(name);
      if (await db.JobBoards.AnyAsync(b => b.Id != excludedId && b.NormalizedName == normalizedName, cancellationToken))
      {
        errors[nameof(JobBoardInput.Name)] = localizer["Error.NameTaken", name];
      }
    }

    string? url = null;
    try
    {
      url = Normalize.WebUrl(input.Url);
    }
    catch (ArgumentException)
    {
      errors[nameof(JobBoardInput.Url)] = localizer["Error.UrlInvalid"];
    }

    if (url is not null && await db.JobBoards.AnyAsync(b => b.Id != excludedId && b.Url == url, cancellationToken))
    {
      errors[nameof(JobBoardInput.Url)] = localizer["Error.UrlTaken", url];
    }

    string? feedUrl = null;
    if (!string.IsNullOrWhiteSpace(input.FeedUrl))
    {
      try
      {
        feedUrl = Normalize.WebUrl(input.FeedUrl);
      }
      catch (ArgumentException)
      {
        errors[nameof(JobBoardInput.FeedUrl)] = localizer["Error.UrlInvalid"];
      }
    }

    if (feedUrl is not null && await db.JobBoards.AnyAsync(b => b.Id != excludedId && b.FeedUrl == feedUrl, cancellationToken))
    {
      errors[nameof(JobBoardInput.FeedUrl)] = localizer["Error.FeedUrlTaken", feedUrl];
    }

    if (errors.Count > 0)
    {
      throw new ValidationFailedException(errors);
    }

    var description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
    return new NormalizedJobBoard(name!, url!, description, feedUrl);
  }

  private static async Task<JobBoard> FindBoardAsync(IKarajobDbContext db, Guid id, CancellationToken cancellationToken)
  {
    return await db.JobBoards.FirstOrDefaultAsync(b => b.Id == id, cancellationToken)
      ?? throw new KeyNotFoundException($"Job board {id} was not found.");
  }

  private static bool Matches(JobBoard board, string term)
  {
    return board.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
      || board.Url.Contains(term, StringComparison.OrdinalIgnoreCase);
  }

  private static async Task<Dictionary<Guid, int>> CountVacanciesAsync(IKarajobDbContext db, CancellationToken cancellationToken)
  {
    var rows = await db.Vacancies
      .Where(v => v.JobBoardId != null)
      .GroupBy(v => v.JobBoardId!.Value)
      .Select(g => new { BoardId = g.Key, Count = g.Count() })
      .ToListAsync(cancellationToken);
    return rows.ToDictionary(r => r.BoardId, r => r.Count);
  }

  private static JobBoardListItem ToItem(JobBoard board, int vacancyCount = 0)
  {
    return new JobBoardListItem(board.Id, board.Name, board.Url, board.Description, IconUrl(board.Url), board.FeedUrl, vacancyCount, board.RequiresPaidSubscription);
  }

  internal static string IconUrl(string boardUrl)
  {
    return $"https://{new Uri(boardUrl).Host}/favicon.ico";
  }

  private record NormalizedJobBoard(string Name, string Url, string? Description, string? FeedUrl);
}
