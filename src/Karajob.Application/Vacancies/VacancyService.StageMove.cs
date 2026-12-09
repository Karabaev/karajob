namespace Karajob.Application.Vacancies;

public partial class VacancyService
{
  public Task<VacancyMoveResult> MoveVacancyAsync(
    Guid vacancyId,
    VacancyMoveInput input,
    CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
