namespace Karajob.Application.Scanning;

// Description is Markdown; null when the provider's list response has none (SmartRecruiters: see IAtsDescriptionReader).
public record AtsPosting(
  string ExternalId,
  string Title,
  string Url,
  string? Location,
  bool IsRemote,
  string? Description,
  DateTime? PublishedAt);
