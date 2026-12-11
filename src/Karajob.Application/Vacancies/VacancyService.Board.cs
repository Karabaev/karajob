using Karajob.Application.Cvs;
using Karajob.Application.Common;
using Karajob.Application.Companies;
using Karajob.Domain.Applications;
using Karajob.Domain.Common;
using Karajob.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Application.Vacancies;

public partial class VacancyService
{
  public async Task<BoardView> GetBoardAsync(Guid? trackId, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var columns = BoardMoves.Columns;
    var query = db.Vacancies.AsNoTracking().Where(v => columns.Contains(v.Stage));
    if (trackId is { } id)
    {
      query = query.Where(v => v.Matches.Any(m => m.TrackId == id));
    }

    var vacancies = await query.Include(v => v.Application).ToListAsync(cancellationToken);
    var companyIds = vacancies.Where(v => v.CompanyId is not null).Select(v => v.CompanyId!.Value).Distinct().ToList();
    var roleIds = vacancies.Where(v => v.RoleId is not null).Select(v => v.RoleId!.Value).Distinct().ToList();
    var companies = await db.Companies.AsNoTracking()
      .Where(c => companyIds.Contains(c.Id))
      .ToDictionaryAsync(c => c.Id, cancellationToken);
    var roleNames = await db.Roles.AsNoTracking()
      .Where(r => roleIds.Contains(r.Id))
      .ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);

    var vacancyIds = vacancies.Select(v => v.Id).ToList();
    var activity = await db.ApplicationEvents.AsNoTracking()
      .Where(e => vacancyIds.Contains(e.VacancyId))
      .GroupBy(e => e.VacancyId)
      .Select(g => new
      {
        VacancyId = g.Key,
        StageEnteredAt = g.Where(e => e.Type == ApplicationEventType.StageChanged).Max(e => e.OccurredAt),
        LastActivity = g.Max(e => e.OccurredAt),
      })
      .ToDictionaryAsync(a => a.VacancyId, cancellationToken);
    var maturationDays = await db.SearchGoals.AsNoTracking().Select(g => g.MaturationDays).SingleAsync(cancellationToken);
    var now = timeProvider.GetUtcNow().UtcDateTime;
    var zone = currentUser.TimeZone;

    var cards = vacancies
      .OrderByDescending(v => v.DiscoveredAt)
      .Select(v =>
      {
        var events = activity[v.Id];
        var company = v.CompanyId is { } companyId ? companies[companyId] : null;
        return new BoardCard(
          v.Id,
          v.Url,
          v.Title,
          company?.Name,
          v.RoleId is { } roleId ? roleNames[roleId] : null,
          v.Stage,
          v.Application?.Outcome,
          events.StageEnteredAt,
          StaleApplicationRule.IdleDays(events.StageEnteredAt, now, zone),
          v.Stage == VacancyStage.Applied && StaleApplicationRule.IsStale(events.LastActivity, now, maturationDays, zone),
          company is null ? null : CompanyService.IconUrl(company));
      })
      .ToList();

    var closedOutcomes = Enum.GetValues<ApplicationOutcome>()
      .ToDictionary(o => o, o => cards.Count(c => c.Stage == VacancyStage.Closed && c.Outcome == o));
    return new BoardView(cards, closedOutcomes);
  }

  public async Task MoveAsync(Guid vacancyId, VacancyStage expectedStage, VacancyStage target, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var vacancy = await FindVacancyAsync(db, vacancyId, cancellationToken);
    EnsureStage(vacancy, expectedStage);

    var kind = BoardMoves.Classify(vacancy.Stage, target);
    if (kind != BoardMoveKind.Direct)
    {
      throw Failure(kind is BoardMoveKind.Apply or BoardMoveKind.Close ? localizer["Error.MoveNeedsDialog"] : localizer["Error.MoveInvalid"]);
    }

    try
    {
      vacancy.MoveTo(target, timeProvider.GetUtcNow().UtcDateTime);
    }
    catch (StageTransitionException)
    {
      throw Failure(localizer["Error.MoveInvalid"]);
    }

    await db.SaveChangesAsync(cancellationToken);
  }

  public async Task<ApplyOptions> GetApplyOptionsAsync(Guid vacancyId, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var draft = await db.Vacancies.AsNoTracking()
      .Where(v => v.Id == vacancyId)
      .Select(v => new { v.CoverLetterDraft })
      .FirstOrDefaultAsync(cancellationToken)
      ?? throw new KeyNotFoundException($"Vacancy {vacancyId} was not found.");

    var matchedIds = await db.VacancyMatches.AsNoTracking()
      .Where(m => m.VacancyId == vacancyId)
      .Select(m => m.TrackId)
      .ToListAsync(cancellationToken);

    var tracks = await db.Tracks.AsNoTracking()
      .Where(h => matchedIds.Contains(h.Id))
      .OrderBy(h => h.Name)
      .Select(h => new { h.Id, h.Name, h.PrimaryCvDocumentId })
      .ToListAsync(cancellationToken);
    var primaryIds = tracks.Where(h => h.PrimaryCvDocumentId is not null).Select(h => h.PrimaryCvDocumentId!.Value).ToList();
    var documents = await db.CvDocuments.AsNoTracking()
      .Include(d => d.Versions)
      .Where(d => primaryIds.Contains(d.Id))
      .ToDictionaryAsync(d => d.Id, cancellationToken);
    var tagItems = documents.Count == 0 ? [] : await CvTagItems.LoadAsync(db, cancellationToken);

    var options = tracks
      .Select(h =>
      {
        if (h.PrimaryCvDocumentId is not { } documentId || !documents.TryGetValue(documentId, out var document))
        {
          return new ApplyTrackOption(h.Id, h.Name, null, [], []);
        }

        var versions = document.Versions
          .OrderByDescending(v => v.CreatedAt)
          .ThenByDescending(v => v.Id)
          .Select(v => new CvVersionOption(v.Id, v.CreatedAt))
          .ToList();
        return new ApplyTrackOption(h.Id, h.Name, document.Name, CvTagItems.From(document.Tags, tagItems), versions);
      })
      .ToList();
    return new ApplyOptions(options, draft.CoverLetterDraft);
  }

  public async Task ApplyAsync(Guid vacancyId, VacancyStage expectedStage, ApplyInput input, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var vacancy = await FindVacancyAsync(db, vacancyId, cancellationToken);
    EnsureStage(vacancy, expectedStage);

    var errors = new Dictionary<string, string>();
    if (vacancy.Matches.All(m => m.TrackId != input.TrackId))
    {
      errors[nameof(ApplyInput.TrackId)] = localizer["Error.TrackMismatch"];
    }

    var cvDocumentId = await db.CvVersions
      .Where(v => v.Id == input.CvVersionId)
      .Select(v => (Guid?)v.CvDocumentId)
      .SingleOrDefaultAsync(cancellationToken);
    if (cvDocumentId is null)
    {
      errors[nameof(ApplyInput.CvVersionId)] = localizer["Error.CvVersionNotFound"];
    }
    else if (!await db.Tracks.AnyAsync(t => t.Id == input.TrackId && t.PrimaryCvDocumentId == cvDocumentId, cancellationToken)
      && !errors.ContainsKey(nameof(ApplyInput.TrackId)))
    {
      errors[nameof(ApplyInput.CvVersionId)] = localizer["Error.CvVersionNotOfTrack"];
    }

    var now = timeProvider.GetUtcNow().UtcDateTime;
    var appliedAt = UtcGuard.Ensure(input.AppliedAt);
    var last = vacancy.Events.Where(e => e.Type == ApplicationEventType.StageChanged).Max(e => e.OccurredAt);
    if (appliedAt > now)
    {
      errors[nameof(ApplyInput.AppliedAt)] = localizer["Error.AppliedAtInFuture"];
    }
    else if (UserTime.LocalDate(appliedAt, currentUser.TimeZone) < UserTime.LocalDate(last, currentUser.TimeZone))
    {
      errors[nameof(ApplyInput.AppliedAt)] = localizer["Error.AppliedAtBeforeStage"];
    }
    else if (appliedAt < last)
    {
      // The dialog picks a day, not a time; moving to the last transition keeps the timeline ordered.
      appliedAt = last;
    }

    if (errors.Count > 0)
    {
      throw new ValidationFailedException(errors);
    }

    try
    {
      vacancy.Apply(input.TrackId, input.CvVersionId, input.Channel, appliedAt, BlankToNull(input.CoverLetter));
    }
    catch (StageTransitionException)
    {
      throw Failure(localizer["Error.CannotApplyAtStage"]);
    }

    await db.SaveChangesAsync(cancellationToken);
  }

  public async Task CloseAsync(Guid vacancyId, VacancyStage expectedStage, ApplicationOutcome outcome, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var vacancy = await FindVacancyAsync(db, vacancyId, cancellationToken);
    EnsureStage(vacancy, expectedStage);

    try
    {
      vacancy.Close(outcome, timeProvider.GetUtcNow().UtcDateTime);
    }
    catch (StageTransitionException)
    {
      throw Failure(localizer["Error.CannotCloseAtStage"]);
    }

    await db.SaveChangesAsync(cancellationToken);
  }

  public async Task ReopenAsync(
    Guid vacancyId,
    VacancyStage expectedStage,
    VacancyStage target,
    string? note = null,
    CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var vacancy = await FindVacancyAsync(db, vacancyId, cancellationToken);
    EnsureStage(vacancy, expectedStage);

    var now = timeProvider.GetUtcNow().UtcDateTime;
    try
    {
      vacancy.Reopen(target, now);
    }
    catch (StageTransitionException)
    {
      throw Failure(localizer["Error.CannotReopen"]);
    }

    AddNoteEvent(vacancy, note, now);
    await db.SaveChangesAsync(cancellationToken);
  }

  private static ValidationFailedException Failure(string message)
  {
    return new ValidationFailedException(new Dictionary<string, string> { [string.Empty] = message });
  }
}
