using Karajob.Domain.Companies;

namespace Karajob.Application.Companies;

public enum UpsertOutcome
{
  Created = 0,
  Updated = 1,
  Unchanged = 2,
}

public record CompanyUpsertInput(
  string Name,
  string? Slug = null,
  string? Website = null,
  string? Description = null,
  IReadOnlyList<string>? Domains = null,
  IReadOnlyList<string>? Aliases = null,
  IReadOnlyList<string>? Locations = null,
  string? CareersUrl = null,
  string? LinkedInUrl = null);

public record CompanyUpsertResult(
  Guid CompanyId,
  string Slug,
  string Name,
  UpsertOutcome Outcome,
  bool NeedsReview,
  IReadOnlyList<string> Warnings);

public record CompanyLookupInput(
  string Name,
  string? Slug = null,
  string? Website = null,
  IReadOnlyList<string>? Domains = null,
  IReadOnlyList<string>? Aliases = null);

public record CompanyLookupResult(bool Exists, CompanyProfile? Company);

public record CompanyProjectInput(
  string CompanySlug,
  string Name,
  ProjectStatus? Status = null,
  string? Engine = null,
  string? Genre = null,
  string? Url = null);

public record CompanyProjectResult(
  Guid ProjectId,
  string CompanySlug,
  string Name,
  UpsertOutcome Outcome,
  IReadOnlyList<string> Warnings);
