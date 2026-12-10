namespace Karajob.Application.Vacancies;

public partial class IngestService
{
  public Task<VacancyUpdateResult> UpdateVacancyAsync(
    Guid vacancyId,
    VacancyUpdateInput input,
    CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
