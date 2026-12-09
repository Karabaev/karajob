using Karajob.Application.Common;
using Karajob.Application.Companies;
using Karajob.Application.Persistence;
using Karajob.Application.Resources;
using Karajob.Domain.Applications;
using Karajob.Domain.Companies;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Vacancies;

public class VacancyReadService(
  IKarajobDbContextFactory dbContextFactory,
  CompanyService companyService,
  IStringLocalizer<VacancyMessages> localizer)
{
  public async Task<VacancySearchResult> SearchAsync(VacancySearchQuery query, CancellationToken cancellationToken = default)
  {
    if (query.Limit is < 1 or > VacancySearchQuery.MaxLimit)
    {
      throw new ValidationFailedException(new Dictionary<string, string>
      {
        [nameof(VacancySearchQuery.Limit)] = localizer["Error.SearchLimitInvalid", 1, VacancySearchQuery.MaxLimit],
      });
    }

    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var filtered = db.Vacancies.AsNoTracking();
    if (query.Stage is { } stage)
    {
      filtered = filtered.Where(v => v.Stage == stage);
    }

    if (query.TrackId is { } trackId)
    {
      filtered = filtered.Where(v => v.Matches.Any(m => m.TrackId == trackId));
    }

    IEnumerable<Vacancy> vacancies = await filtered
      .Include(v => v.Matches)
      .Include(v => v.Application)
      .Include(v => v.Events.Where(e => e.Type == ApplicationEventType.StageChanged))
      .ToListAsync(cancellationToken);
    var companies = await db.Companies.AsNoTracking().ToDictionaryAsync(c => c.Id, cancellationToken);
    var roles = await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);
    var trackNames = await db.Tracks.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

    // SQLite LIKE does not fold case for Cyrillic, so the text filters run in memory.
    var company = query.Company?.Trim();
    if (!string.IsNullOrEmpty(company))
    {
      vacancies = vacancies.Where(v => v.CompanyId is { } id && IsCalled(companies[id], company));
    }

    var text = query.Text?.Trim();
    if (!string.IsNullOrEmpty(text))
    {
      vacancies = vacancies.Where(v =>
        Contains(v.Title, text)
        || v.RoleId is { } roleId && Contains(roles[roleId], text)
        || v.CompanyId is { } companyId && Contains(companies[companyId].Name, text));
    }

    var found = vacancies
      .OrderByDescending(v => v.DiscoveredAt)
      .ThenByDescending(v => v.Id)
      .ToList();
    var items = found
      .Take(query.Limit)
      .Select(v => new VacancySearchItem(
        v.Id,
        v.Url,
        v.Title,
        v.CompanyId is { } companyId ? companies[companyId].Name : null,
        v.RoleId is { } roleId ? roles[roleId] : null,
        v.Stage,
        v.Source,
        v.Matches
          .Select(m => new VacancyTrackRef(m.TrackId, trackNames[m.TrackId], m.Score))
          .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
          .ToList(),
        v.DiscoveredAt,
        v.Events.Max(e => (DateTime?)e.OccurredAt),
        v.Application?.AppliedAt,
        v.Application?.Outcome))
      .ToList();
    return new VacancySearchResult(found.Count, items);
  }

  public async Task<VacancyCard?> FindAsync(Guid vacancyId, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var vacancy = await db.Vacancies.AsNoTracking()
      .Include(v => v.Matches)
      .Include(v => v.Events)
      .Include(v => v.Application)
      .FirstOrDefaultAsync(v => v.Id == vacancyId, cancellationToken);
    if (vacancy is null) return null;

    var trackNames = await db.Tracks.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
    var platformIds = vacancy.Platforms.Select(p => p.PlatformId).ToList();
    var platforms = await db.Platforms.AsNoTracking()
      .Where(p => platformIds.Contains(p.Id))
      .Select(p => p.Name)
      .ToListAsync(cancellationToken);
    var engineIds = vacancy.Engines.Select(e => e.EngineId).ToList();
    var engines = await db.Engines.AsNoTracking()
      .Where(e => engineIds.Contains(e.Id))
      .Select(e => e.Name)
      .ToListAsync(cancellationToken);

    return new VacancyCard(
      vacancy.Id,
      vacancy.Url,
      vacancy.Title,
      vacancy.Stage,
      vacancy.Source,
      vacancy.DismissReason,
      vacancy.DiscoveredAt,
      vacancy.PublishedAt,
      await db.Roles.Where(r => r.Id == vacancy.RoleId).Select(r => r.Name).FirstOrDefaultAsync(cancellationToken),
      await db.Locations.Where(l => l.Id == vacancy.LocationId).Select(l => l.Name).FirstOrDefaultAsync(cancellationToken),
      await db.Languages.Where(l => l.Id == vacancy.LanguageId).Select(l => l.Code).FirstOrDefaultAsync(cancellationToken),
      WorkFormatNames.Of(vacancy.WorkFormat ?? WorkFormat.None),
      platforms.Order(StringComparer.OrdinalIgnoreCase).ToList(),
      engines.Order(StringComparer.OrdinalIgnoreCase).ToList(),
      await db.JobBoards.Where(b => b.Id == vacancy.JobBoardId).Select(b => b.Name).FirstOrDefaultAsync(cancellationToken),
      vacancy.Salary?.Min,
      vacancy.Salary?.Max,
      vacancy.Salary?.Currency,
      vacancy.Description,
      vacancy.Notes,
      vacancy.CoverLetterDraft,
      vacancy.Matches
        .Select(m => new VacancyMatchInfo(m.TrackId, trackNames[m.TrackId], m.Score, m.Rationale, m.MatchedBy))
        .OrderBy(m => m.TrackName, StringComparer.OrdinalIgnoreCase)
        .ToList(),
      await BuildApplicationAsync(db, vacancy.Application, trackNames, cancellationToken),
      vacancy.Events.OrderByDescending(e => e.OccurredAt).Select(VacancyService.ToItem).ToList(),
      await BuildCompanyAsync(db, vacancy.CompanyId, cancellationToken));
  }

  private static async Task<VacancyApplicationInfo?> BuildApplicationAsync(
    IKarajobDbContext db,
    JobApplication? application,
    IReadOnlyDictionary<Guid, string> trackNames,
    CancellationToken cancellationToken)
  {
    if (application is null) return null;

    var version = await db.CvVersions.AsNoTracking().SingleAsync(v => v.Id == application.CvVersionId, cancellationToken);
    var cvName = await db.CvDocuments
      .Where(d => d.Id == version.CvDocumentId)
      .Select(d => d.Name)
      .SingleAsync(cancellationToken);
    return new VacancyApplicationInfo(
      application.TrackId,
      trackNames[application.TrackId],
      version.CvDocumentId,
      cvName,
      version.Id,
      version.FileName,
      application.Channel,
      application.AppliedAt,
      application.CoverLetter,
      application.Outcome);
  }

  private async Task<VacancyCompanyInfo?> BuildCompanyAsync(IKarajobDbContext db, Guid? companyId, CancellationToken cancellationToken)
  {
    if (companyId is null) return null;

    var slug = await db.Companies.Where(c => c.Id == companyId).Select(c => c.Slug).SingleAsync(cancellationToken);
    var company = await companyService.FindBySlugAsync(slug, cancellationToken)
      ?? throw new InvalidOperationException($"Company {slug} was not found.");
    var locations = await db.Locations.AsNoTracking()
      .Where(l => company.LocationIds.Contains(l.Id))
      .Select(l => l.Name)
      .ToListAsync(cancellationToken);
    return new VacancyCompanyInfo(
      company.Slug,
      company.Name,
      company.Website,
      company.CareersUrl,
      company.Description,
      company.Domains,
      company.Aliases,
      locations.Order(StringComparer.OrdinalIgnoreCase).ToList(),
      company.NeedsReview,
      company.Note,
      company.IsBlacklisted,
      company.Projects);
  }

  private static bool IsCalled(Company company, string term)
  {
    return Contains(company.Name, term) || Contains(company.Slug, term) || company.Aliases.Any(a => Contains(a.Value, term));
  }

  private static bool Contains(string? value, string term)
  {
    return value is not null && value.Contains(term, StringComparison.OrdinalIgnoreCase);
  }
}
