using Karajob.Application.Common;
using Karajob.Application.Persistence;
using Karajob.Domain.Catalogs;
using Karajob.Domain.Tracks;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Application.SearchContexts;

public class SearchContextService(IKarajobDbContextFactory dbContextFactory)
{
  private static readonly TrackStatus[] ActiveStatuses = [TrackStatus.Active, TrackStatus.Expanded];

  public async Task<SearchContext> GetAsync(CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var roles = await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);
    var locations = await db.Locations.AsNoTracking().ToDictionaryAsync(l => l.Id, l => l.Name, cancellationToken);
    var platforms = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);
    var engines = await db.Engines.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.Name, cancellationToken);
    var languageCodes = await db.Languages.AsNoTracking().ToDictionaryAsync(l => l.Id, l => l.Code, cancellationToken);
    var hierarchy = new LocationHierarchy(await db.LocationParents.AsNoTracking().ToListAsync(cancellationToken));

    var goal = await db.SearchGoals.AsNoTracking().SingleAsync(cancellationToken);
    var goalLocationIds = await db.SearchGoalLocations.AsNoTracking().Select(l => l.LocationId).ToListAsync(cancellationToken);
    var goalPlatformIds = await db.SearchGoalPlatforms.AsNoTracking().Select(p => p.PlatformId).ToListAsync(cancellationToken);
    var goalEngineIds = await db.SearchGoalEngines.AsNoTracking().Select(e => e.EngineId).ToListAsync(cancellationToken);
    var goalSummary = new SearchGoalSummary(
      goal.RoleId is { } roleId ? roles[roleId] : null,
      NamesOf(goalLocationIds, locations),
      NamesOf(hierarchy.FittingFor(goalLocationIds), locations),
      NamesOf(goalPlatformIds, platforms),
      NamesOf(goalEngineIds, engines),
      goal.Industries,
      goal.MustHave,
      goal.WeeklyApplicationTarget,
      goal.Deadline,
      goal.DesiredMonthlyIncome,
      goal.IncomeCurrency);

    var cvDocuments = await db.CvDocuments.AsNoTracking().ToListAsync(cancellationToken);
    var cvNames = cvDocuments.ToDictionary(d => d.Id, d => d.Name);
    var versionsByCv = (await db.CvVersions.AsNoTracking().ToListAsync(cancellationToken))
      .ToLookup(v => v.CvDocumentId);
    var cvs = cvDocuments
      .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
      .Select(d => new CvSummary(
        d.Id,
        d.Name,
        languageCodes[d.LanguageId],
        versionsByCv[d.Id]
          .OrderByDescending(v => v.CreatedAt)
          .Select(v => new CvVersionSummary(v.Id, v.FileName, v.Comment, v.CreatedAt))
          .ToList()))
      .ToList();

    var tracks = await db.Tracks.AsNoTracking().Where(t => ActiveStatuses.Contains(t.Status)).ToListAsync(cancellationToken);
    var locationIdsByTrack = (await db.TrackLocations.AsNoTracking().ToListAsync(cancellationToken))
      .ToLookup(l => l.TrackId, l => l.LocationId);
    var trackSummaries = tracks
      .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
      .Select(t => new TrackSummary(
        t.Id,
        t.Name,
        roles[t.RoleId],
        NamesOf(t.AdditionalRoles.Select(r => r.RoleId), roles),
        NamesOf(locationIdsByTrack[t.Id], locations),
        NamesOf(hierarchy.FittingFor(locationIdsByTrack[t.Id]), locations),
        WorkFormatNames.Of(t.WorkFormat),
        languageCodes[t.LanguageId],
        t.Positioning,
        t.Status,
        t.PrimaryCvDocumentId,
        t.PrimaryCvDocumentId is { } cvId ? cvNames[cvId] : null))
      .ToList();

    var coverLetterInstructions = await db.Users.AsNoTracking()
      .Where(u => u.Id == goal.UserId)
      .Select(u => u.CoverLetterInstructions)
      .SingleAsync(cancellationToken);

    return new SearchContext(goalSummary, trackSummaries, cvs, coverLetterInstructions);
  }

  private static IReadOnlyList<string> NamesOf(IEnumerable<Guid> ids, IReadOnlyDictionary<Guid, string> names)
  {
    return ids.Select(id => names[id]).Order(StringComparer.OrdinalIgnoreCase).ToList();
  }
}
