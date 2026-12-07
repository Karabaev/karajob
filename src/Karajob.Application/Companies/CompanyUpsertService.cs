using Karajob.Application.Persistence;
using Karajob.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Companies;

public class CompanyUpsertService(
  CompanyService companies,
  IKarajobDbContextFactory dbContextFactory,
  IStringLocalizer<CompanyMessages> localizer)
{
  public Task<CompanyUpsertResult> UpsertAsync(CompanyUpsertInput input, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  public Task<CompanyProjectResult> AddProjectAsync(CompanyProjectInput input, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
