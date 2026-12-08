using Karajob.Domain.Tracks;

namespace Karajob.Application.Vacancies;

public record VacancyIngestInput(
  string Url,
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
  string? Description = null);

public record VacancyIngestResult(
  Guid VacancyId,
  bool AlreadyExisted,
  Guid? CompanyId,
  IReadOnlyList<string> Warnings);
