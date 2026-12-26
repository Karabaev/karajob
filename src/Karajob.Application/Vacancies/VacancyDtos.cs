using Karajob.Application.Cvs;
using Karajob.Domain.Applications;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;

namespace Karajob.Application.Vacancies;

public record VacancyInput(
  string Url,
  string? Title,
  Guid? CompanyId,
  Guid? RoleId,
  Guid? LocationId,
  Guid? JobBoardId,
  IReadOnlyList<Guid> PlatformIds,
  IReadOnlyList<Guid> EngineIds,
  Guid? LanguageId,
  WorkFormat? WorkFormat,
  long? SalaryMin,
  long? SalaryMax,
  string? SalaryCurrency,
  IReadOnlyList<Guid> TrackIds,
  string? Description,
  string? Notes,
  string? CoverLetterDraft = null);

public record VacancyListItem(
  Guid Id,
  string Url,
  string? Title,
  string? CompanyName,
  string? RoleName,
  VacancyStage Stage,
  DateTime DiscoveredAt,
  string? Notes,
  VacancySource Source,
  string? CompanyIconUrl = null);

public record VacancyDetails(
  Guid Id,
  string Url,
  string? Title,
  Guid? CompanyId,
  string? CompanyName,
  Guid? RoleId,
  Guid? LocationId,
  Guid? JobBoardId,
  string? JobBoardName,
  IReadOnlyList<Guid> PlatformIds,
  IReadOnlyList<Guid> EngineIds,
  Guid? LanguageId,
  WorkFormat? WorkFormat,
  long? SalaryMin,
  long? SalaryMax,
  string? SalaryCurrency,
  IReadOnlyList<Guid> TrackIds,
  string? Description,
  string? Notes,
  string? CoverLetterDraft,
  VacancySource Source,
  VacancyStage Stage,
  DismissReason? DismissReason,
  DateTime DiscoveredAt,
  Guid? ApplicationTrackId,
  string? CoverLetter,
  IReadOnlyList<TimelineItem> Timeline,
  IReadOnlyList<SimilarVacancy> Similar,
  VacancyStage? ClosedFromStage,
  VacancyStage? ReopenTarget,
  IReadOnlyList<VacancyMatchInfo> Matches,
  string? CompanySlug = null,
  string? CompanyIconUrl = null,
  string? JobBoardIconUrl = null)
{
  public bool HasApplication => ApplicationTrackId is not null;
}

public record TimelineItem(
  Guid Id,
  ApplicationEventType Type,
  DateTime OccurredAt,
  VacancyStage? FromStage,
  VacancyStage? ToStage,
  string? Note,
  MeetingItem? Meeting = null);

public record MeetingItem(DateTime EndUtc, string TimeZoneId, string? CallUrl, string? CalendarEventId, string? CalendarEventUrl);

public record MeetingInput(
  DateTime EndUtc,
  string? TimeZoneId = null,
  string? CallUrl = null,
  string? CalendarEventId = null,
  string? CalendarEventUrl = null);

public record SimilarVacancy(Guid Id, string Url, string? Title, string RoleName, VacancyStage Stage, DateTime DiscoveredAt);

public record VacancyEventInput(ApplicationEventType Type, DateTime OccurredAt, string? Note, MeetingInput? Meeting = null);

public record QuickAddInput(string Url, string? Note, string? Title = null, string? Description = null);

public record QuickAddResult(Guid VacancyId, bool AlreadyExisted, VacancyStage Stage);

public record ExistingVacancy(
  Guid Id,
  string Url,
  string? Title,
  string? CompanyName,
  VacancyStage Stage,
  string? CompanyIconUrl = null,
  VacancyStage? ReopenTarget = null,
  bool HasDescription = false);

public record DismissInput(DismissReason Reason, string? Comment);

public record BoardCard(
  Guid Id,
  string Url,
  string? Title,
  string? CompanyName,
  string? RoleName,
  VacancyStage Stage,
  ApplicationOutcome? Outcome,
  DateTime StageEnteredAt,
  int StageDays,
  bool IsStale,
  string? CompanyIconUrl = null);

public record BoardView(IReadOnlyList<BoardCard> Cards, IReadOnlyDictionary<ApplicationOutcome, int> ClosedOutcomes);

public record ApplyInput(Guid TrackId, Guid CvVersionId, ApplicationChannel Channel, DateTime AppliedAt, string? CoverLetter);

public record ApplyOptions(IReadOnlyList<ApplyTrackOption> Tracks, string? CoverLetterDraft);

public record CoverLetterDraftResult(Guid VacancyId, bool Saved, bool ReplacedExisting);

public record ApplyTrackOption(Guid Id, string Name, string? CvName, IReadOnlyList<TagItem> CvTags, IReadOnlyList<CvVersionOption> CvVersions);

public record CvVersionOption(Guid Id, DateTime CreatedAt);

public record VacancyMatchResult(
  Guid VacancyId,
  Guid TrackId,
  string TrackName,
  int Score,
  string Rationale,
  MatchAuthor MatchedBy,
  bool Created);

public record VacancyMoveInput(
  VacancyStage Target,
  ApplicationOutcome? Outcome = null,
  DismissReason? Reason = null,
  string? Comment = null,
  IReadOnlyList<Guid>? TrackIds = null);

public record VacancyMoveResult(Guid VacancyId, VacancyStage From, VacancyStage To);
