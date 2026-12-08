using Karajob.Domain.Tracks;

namespace Karajob.Application.Tracks;

public record TrackInput(
  string Name,
  Guid? RoleId,
  IReadOnlyList<Guid> LocationIds,
  IReadOnlyList<Guid> PlatformIds,
  IReadOnlyList<Guid> EngineIds,
  IReadOnlyList<string> Industries,
  IReadOnlyList<string> TitleKeywords,
  IReadOnlyList<string> TitleStopWords,
  WorkFormat WorkFormat,
  Guid? LanguageId,
  string? Positioning,
  Guid? PrimaryCvDocumentId,
  TrackStatus Status,
  IReadOnlyList<Guid> AdditionalRoleIds);

public record TrackListItem(
  Guid Id,
  string Name,
  Guid RoleId,
  string Role,
  WorkFormat WorkFormat,
  string LanguageCode,
  TrackStatus Status,
  IReadOnlyList<string> PlatformNames,
  IReadOnlyList<Guid> AdditionalRoleIds)
{
  public bool HasRole(Guid roleId)
  {
    return RoleId == roleId || AdditionalRoleIds.Contains(roleId);
  }
}

public record TrackDetails(
  Guid Id,
  string Name,
  Guid RoleId,
  IReadOnlyList<Guid> LocationIds,
  IReadOnlyList<Guid> PlatformIds,
  IReadOnlyList<Guid> EngineIds,
  IReadOnlyList<string> Industries,
  IReadOnlyList<string> TitleKeywords,
  IReadOnlyList<string> TitleStopWords,
  WorkFormat WorkFormat,
  Guid LanguageId,
  string? Positioning,
  Guid? PrimaryCvDocumentId,
  TrackStatus Status,
  DateTime? StartedAt,
  DateTime? PeriodStartedAt,
  IReadOnlyList<Guid> AdditionalRoleIds);

public record CvOption(Guid Id, string Name, string LanguageCode);
