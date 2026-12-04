using Karajob.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Companies;

public class CompanyImportParser(IStringLocalizer<CompanyMessages> localizer)
{
  public IReadOnlyList<CompanyImportRow> Parse(string content, CompanyImportFormat format)
  {
    throw new NotImplementedException();
  }
}
