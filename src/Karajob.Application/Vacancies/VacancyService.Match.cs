namespace Karajob.Application.Vacancies;

public partial class VacancyService
{
  public Task<VacancyMatchResult> SetMatchAsync(
    Guid vacancyId,
    Guid trackId,
    int score,
    string rationale,
    CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
