using System.ComponentModel;
using Karajob.Application.Common;
using Karajob.Application.Vacancies;
using Karajob.Domain.Tracks;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Karajob.Web.Mcp;

[McpServerToolType]
public class VacancyTools
{
  [McpServerTool(Name = "ingest_vacancy", Destructive = false, Idempotent = true, UseStructuredContent = true)]
  [Description(
    "Adds a vacancy to the Inbox from its link and the fields read from the posting. The card is marked as added by AI and is never put on the board. "
    + "If a vacancy with this link already exists, nothing is created: the existing id is returned with alreadyExisted = true. "
    + "The company is found in the shared directory by its website domain or name, or created and marked \"needs review\". "
    + "Role, location, language and currency must match the directory; a value that does not match is not saved and is named in the warnings. "
    + "Read the warnings: they also report similar vacancies (same company and role).")]
  public static Task<VacancyIngestResult> IngestVacancyAsync(
    IngestService service,
    [Description("The link to the vacancy posting.")] string url,
    [Description("The vacancy title as posted. Omitted: read from the page.")] string? title = null,
    [Description("The employer's name.")] string? companyName = null,
    [Description("The company's own website, never a job board or ATS page. Its domain identifies the company.")] string? companyWebsite = null,
    [Description("Role name from the directory, for example \"Unity Developer\".")] string? role = null,
    [Description("Location name from the directory, for example \"EU\" or \"Serbia\".")] string? location = null,
    WorkFormat? workFormat = null,
    [Description("The posting's language: a directory name or an ISO code, for example \"en\".")] string? language = null,
    [Description("Only if the posting states it; never estimate.")] long? salaryMin = null,
    [Description("Only if the posting states it; never estimate.")] long? salaryMax = null,
    [Description("ISO currency code of the salary, for example \"EUR\".")] string? salaryCurrency = null,
    [Description("The posting's text.")] string? description = null,
    CancellationToken cancellationToken = default)
  {
    var input = new VacancyIngestInput(
      url, title, companyName, companyWebsite, role, location, workFormat, language, salaryMin, salaryMax, salaryCurrency, description);
    return ReportingValidationAsync(() => service.IngestVacancyAsync(input, cancellationToken));
  }

  // The SDK hides the message of any exception but McpException, and the model needs it to correct the call.
  private static async Task<T> ReportingValidationAsync<T>(Func<Task<T>> call)
  {
    try
    {
      return await call();
    }
    catch (ValidationFailedException e)
    {
      throw new McpException(e.Message);
    }
  }
}
