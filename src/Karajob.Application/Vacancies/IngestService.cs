using Karajob.Application.Companies;
using Karajob.Application.Persistence;
using Karajob.Application.Resources;
using Karajob.Application.Users;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Vacancies;

public class IngestService(
  IKarajobDbContextFactory dbContextFactory,
  ICurrentUser currentUser,
  TimeProvider timeProvider,
  IPageTitleReader titleReader,
  CompanyUpsertService companies,
  VacancyService vacancies,
  IStringLocalizer<VacancyMessages> localizer)
{
  public Task<VacancyIngestResult> IngestVacancyAsync(VacancyIngestInput input, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
