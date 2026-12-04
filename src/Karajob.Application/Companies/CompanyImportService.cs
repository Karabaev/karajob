using Karajob.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Companies;

public class CompanyImportService(CompanyService companies, IStringLocalizer<CompanyMessages> localizer)
{
  public Task<CompanyImportResult> ImportAsync(IReadOnlyList<CompanyImportRow> rows, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
