using Karajob.Domain.Tracks;

namespace Karajob.Application.SearchContexts;

public record SearchContext(SearchGoalSummary Goal, IReadOnlyList<TrackSummary> Tracks, IReadOnlyList<CvSummary> Cvs, string? CoverLetterInstructions);

public record SearchGoalSummary(
  string? Role,
  IReadOnlyList<string> Locations,
  IReadOnlyList<string> FittingLocations,
  IReadOnlyList<string> Platforms,
  IReadOnlyList<string> Engines,
  string? Industries,
  string? MustHave,
  int WeeklyApplicationTarget,
  DateOnly? Deadline,
  long? DesiredMonthlyIncome,
  string? IncomeCurrency);

public record TrackSummary(
  Guid Id,
  string Name,
  string Role,
  IReadOnlyList<string> AdditionalRoles,
  IReadOnlyList<string> Locations,
  IReadOnlyList<string> FittingLocations,
  IReadOnlyList<string> WorkFormats,
  string Language,
  string? Positioning,
  TrackStatus Status,
  Guid? PrimaryCvDocumentId,
  string? PrimaryCvName);

public record CvSummary(Guid Id, string Name, string Language, IReadOnlyList<CvVersionSummary> Versions);

public record CvVersionSummary(Guid Id, string FileName, string? Comment, DateTime CreatedAt);
