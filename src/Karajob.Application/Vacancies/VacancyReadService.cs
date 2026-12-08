using Karajob.Application.Companies;
using Karajob.Application.Persistence;
using Karajob.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Vacancies;

public class VacancyReadService(
  IKarajobDbContextFactory dbContextFactory,
  CompanyService companyService,
  IStringLocalizer<VacancyMessages> localizer)
{
  public Task<VacancySearchResult> SearchAsync(VacancySearchQuery query, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  public Task<VacancyCard?> FindAsync(Guid vacancyId, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
