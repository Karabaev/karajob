namespace Karajob.Application.Companies;

public record CompanyProfile(
  string Slug,
  string Name,
  string? Website,
  string? CareersUrl,
  string? LinkedInUrl,
  string? Description,
  IReadOnlyList<string> Domains,
  IReadOnlyList<string> Aliases,
  IReadOnlyList<string> Locations,
  bool NeedsReview,
  string? Note,
  bool IsBlacklisted,
  IReadOnlyList<ProjectItem> Projects);
