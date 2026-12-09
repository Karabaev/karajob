using Karajob.Application.Companies;
using Karajob.Domain.Applications;
using Karajob.Domain.Vacancies;

namespace Karajob.Application.Vacancies;

public record VacancySearchQuery(
  VacancyStage? Stage = null,
  Guid? TrackId = null,
  string? Company = null,
  string? Text = null,
  int Limit = VacancySearchQuery.DefaultLimit)
{
  public const int DefaultLimit = 50;
  public const int MaxLimit = 200;
}

public record VacancySearchResult(int Total, IReadOnlyList<VacancySearchItem> Items);

public record VacancySearchItem(
  Guid Id,
  string Url,
  string? Title,
  string? CompanyName,
  string? Role,
  VacancyStage Stage,
  VacancySource Source,
  IReadOnlyList<VacancyTrackRef> Tracks,
  DateTime DiscoveredAt,
  DateTime? StageEnteredAt,
  DateTime? AppliedAt,
  ApplicationOutcome? Outcome);

public record VacancyTrackRef(Guid TrackId, string Name, int? Score);

public record VacancyCard(
  Guid Id,
  string Url,
  string? Title,
  VacancyStage Stage,
  VacancySource Source,
  DismissReason? DismissReason,
  DateTime DiscoveredAt,
  DateTime? PublishedAt,
  string? Role,
  string? Location,
  string? Language,
  IReadOnlyList<string> WorkFormats,
  IReadOnlyList<string> Platforms,
  IReadOnlyList<string> Engines,
  string? JobBoard,
  long? SalaryMin,
  long? SalaryMax,
  string? SalaryCurrency,
  string? Description,
  string? Notes,
  string? CoverLetterDraft,
  IReadOnlyList<VacancyMatchInfo> Matches,
  VacancyApplicationInfo? Application,
  IReadOnlyList<TimelineItem> Timeline,
  VacancyCompanyInfo? Company);

public record VacancyMatchInfo(Guid TrackId, string TrackName, int? Score, string? Rationale, MatchAuthor MatchedBy);

public record VacancyApplicationInfo(
  Guid TrackId,
  string TrackName,
  Guid CvDocumentId,
  string CvName,
  Guid CvVersionId,
  string CvFileName,
  ApplicationChannel Channel,
  DateTime AppliedAt,
  string? CoverLetter,
  ApplicationOutcome? Outcome);

public record VacancyCompanyInfo(
  string Slug,
  string Name,
  string? Website,
  string? CareersUrl,
  string? Description,
  IReadOnlyList<string> Domains,
  IReadOnlyList<string> Aliases,
  IReadOnlyList<string> Locations,
  bool NeedsReview,
  string? Note,
  bool IsBlacklisted,
  IReadOnlyList<ProjectItem> Projects);
