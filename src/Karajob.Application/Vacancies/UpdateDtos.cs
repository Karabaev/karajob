using Karajob.Domain.Tracks;

namespace Karajob.Application.Vacancies;

public enum VacancyField
{
  Url = 0,
  Title = 1,
  Company = 2,
  Role = 3,
  Location = 4,
  WorkFormat = 5,
  Language = 6,
  Salary = 7,
  Description = 8,
  JobBoard = 9,
  Platforms = 10,
  Engines = 11,
}

public record VacancyUpdateInput(
  string? Url = null,
  string? Title = null,
  string? CompanyName = null,
  string? CompanyWebsite = null,
  string? Role = null,
  string? Location = null,
  WorkFormat? WorkFormat = null,
  string? Language = null,
  long? SalaryMin = null,
  long? SalaryMax = null,
  string? SalaryCurrency = null,
  string? Description = null,
  string? JobBoard = null,
  IReadOnlyList<string>? Platforms = null,
  IReadOnlyList<string>? Engines = null,
  IReadOnlyList<VacancyField>? ClearFields = null);

public record VacancyFieldChange(VacancyField Field, string? OldValue, string? NewValue);

public record VacancyUpdateResult(
  Guid VacancyId,
  IReadOnlyList<VacancyFieldChange> Changes,
  IReadOnlyList<string> Warnings);
