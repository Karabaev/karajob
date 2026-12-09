using System.ComponentModel;
using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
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
    + "The company is found in the shared directory by its website domain or name, or created and marked \"needs review\"; "
    + "an existing company is never changed (use upsert_company for that). If the company cannot be matched, the card is created without it. "
    + "Role, location, language and currency must match the directory; a value that does not match is not saved and is named in the warnings. "
    + "Read the warnings: they also report similar vacancies (same company and role).")]
  public static Task<VacancyIngestResult> IngestVacancyAsync(
    IngestService service,
    [Description("The link to the vacancy posting.")] string url,
    [Description("The vacancy title as posted. Omitted: read from the page.")] string? title = null,
    [Description("The employer's name.")] string? companyName = null,
    [Description("The company's own website, never a job board or ATS page. Its domain identifies the company. Used only with companyName.")] string? companyWebsite = null,
    [Description("Role name from the directory, for example \"Unity Developer\".")] string? role = null,
    [Description("Location name from the directory, for example \"EU\" or \"Serbia\".")] string? location = null,
    WorkFormat? workFormat = null,
    [Description("The posting's language: a directory name or an ISO code, for example \"en\".")] string? language = null,
    [Description("Only if the posting states it; never estimate.")] long? salaryMin = null,
    [Description("Only if the posting states it; never estimate.")] long? salaryMax = null,
    [Description("ISO currency code of the salary, for example \"EUR\". Required with a salary.")] string? salaryCurrency = null,
    [Description("The posting's text.")] string? description = null,
    CancellationToken cancellationToken = default)
  {
    var input = new VacancyIngestInput(
      url, title, companyName, companyWebsite, role, location, workFormat, language, salaryMin, salaryMax, salaryCurrency, description);
    return McpValidation.ReportingValidationAsync(() => service.IngestVacancyAsync(input, cancellationToken));
  }

  [McpServerTool(Name = "search_vacancies", ReadOnly = true, UseStructuredContent = true)]
  [Description(
    "Searches the vacancies of the profile, newest first, and returns them in brief: id, link, title, company, role, stage, source, "
    + "matched tracks with scores and dates. Without filters it covers every stage, including Closed and Dismissed. Filters are combined. "
    + "total counts all matches; when it is larger than the number of items, narrow the filters or raise the limit. "
    + "Use get_vacancy for the full card.")]
  public static Task<VacancySearchResult> SearchVacanciesAsync(
    VacancyReadService service,
    VacancyStage? stage = null,
    [Description("A track id (from get_search_context): only vacancies matched to it.")] Guid? trackId = null,
    [Description("Part of the company's name, slug or alias.")] string? company = null,
    [Description("Part of the vacancy title, role or company name.")] string? text = null,
    [Description("The most items to return, 1 to 200.")] int limit = VacancySearchQuery.DefaultLimit,
    CancellationToken cancellationToken = default)
  {
    var query = new VacancySearchQuery(stage, trackId, company, text, limit);
    return McpValidation.ReportingValidationAsync(() => service.SearchAsync(query, cancellationToken));
  }

  [McpServerTool(Name = "get_vacancy", ReadOnly = true, UseStructuredContent = true)]
  [Description(
    "Returns the full card of a vacancy: description, notes, track matches with scores and rationales, "
    + "the application (track, CV version, channel, cover letter, outcome), the event timeline (newest first), "
    + "and the company with its projects, the profile's note about it and its blacklist flag. Times are UTC.")]
  public static async Task<VacancyCard> GetVacancyAsync(
    VacancyReadService service,
    [Description("A vacancy id (from search_vacancies or ingest_vacancy).")] Guid id,
    CancellationToken cancellationToken)
  {
    return await service.FindAsync(id, cancellationToken)
      ?? throw new McpException($"Vacancy {id} was not found.");
  }

  [McpServerTool(Name = "set_match", Destructive = false, Idempotent = true, UseStructuredContent = true)]
  [Description("Skeleton.")]
  public static Task<VacancyMatchResult> SetMatchAsync(
    VacancyService service,
    Guid vacancyId,
    Guid trackId,
    int score,
    string rationale,
    CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  [McpServerTool(Name = "move_vacancy", Destructive = false, UseStructuredContent = true)]
  [Description("Skeleton.")]
  public static Task<VacancyMoveResult> MoveVacancyAsync(
    VacancyService service,
    Guid vacancyId,
    VacancyStage stage,
    ApplicationOutcome? outcome = null,
    DismissReason? dismissReason = null,
    string? comment = null,
    Guid[]? trackIds = null,
    CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  [McpServerTool(Name = "add_event", Destructive = false, UseStructuredContent = true)]
  [Description("Skeleton.")]
  public static Task<TimelineItem> AddEventAsync(
    VacancyService service,
    Guid vacancyId,
    ApplicationEventType type,
    DateTime? occurredAt = null,
    string? note = null,
    CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
