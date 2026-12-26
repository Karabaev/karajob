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
    + "Read the warnings: they also report similar vacancies (same company, same or related role).")]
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

  [McpServerTool(Name = "update_vacancy", Destructive = true, Idempotent = true, UseStructuredContent = true)]
  [Description(
    "Changes the fields of an existing vacancy, at any stage. Pass only what should change: an omitted or blank field stays as it is, "
    + "and clearFields empties fields. The stage, track matches and scores, notes and the cover letter draft are never touched. "
    + "Role, location, language, currency, job board, platforms and engines must match the directory; a value that does not match is not saved, "
    + "the current one is kept and the warnings name the known values. "
    + "The company is found or created as in ingest_vacancy; an existing company is never changed, and if it cannot be matched the current one is kept. "
    + "Nothing at all is saved when the link is invalid or belongs to another vacancy, the new role does not fit a matched track, "
    + "Url is in clearFields, or a field is both passed and in clearFields. "
    + "changes lists the old and new value of every field that actually changed. Read the warnings.")]
  public static Task<VacancyUpdateResult> UpdateVacancyAsync(
    IngestService service,
    [Description("A vacancy id (from search_vacancies or ingest_vacancy).")] Guid id,
    [Description("The new link to the vacancy posting.")] string? url = null,
    [Description("The vacancy title as posted.")] string? title = null,
    [Description("The employer's name.")] string? companyName = null,
    [Description("The company's own website, never a job board or ATS page. Its domain identifies the company. Used only with companyName.")] string? companyWebsite = null,
    [Description("Role name from the directory, for example \"Unity Developer\".")] string? role = null,
    [Description("Location name from the directory, for example \"EU\" or \"Serbia\".")] string? location = null,
    WorkFormat? workFormat = null,
    [Description("The posting's language: a directory name or an ISO code, for example \"en\".")] string? language = null,
    [Description("Only if the posting states it; never estimate. Passing salaryMin or salaryMax replaces the whole salary: min, max and currency.")] long? salaryMin = null,
    [Description("Only if the posting states it; never estimate. A bound that is not passed is removed from the salary.")] long? salaryMax = null,
    [Description("ISO currency code of the salary, for example \"EUR\". Required with salaryMin or salaryMax; changes nothing without them.")] string? salaryCurrency = null,
    [Description("The posting's text. Replaces the current description.")] string? description = null,
    [Description("Job board name from the directory.")] string? jobBoard = null,
    [Description("Platform names from the directory, for example \"PC\". Replaces the whole list.")] string[]? platforms = null,
    [Description("Engine names from the directory, for example \"Godot\". Replaces the whole list.")] string[]? engines = null,
    [Description("Fields to empty. Url cannot be cleared.")] VacancyField[]? clearFields = null,
    CancellationToken cancellationToken = default)
  {
    var input = new VacancyUpdateInput(
      url, title, companyName, companyWebsite, role, location, workFormat, language, salaryMin, salaryMax, salaryCurrency, description,
      jobBoard, platforms, engines, clearFields);
    return CallForVacancyAsync(id, () => service.UpdateVacancyAsync(id, input, cancellationToken));
  }

  [McpServerTool(Name = "save_cover_letter_draft", Destructive = true, Idempotent = true, UseStructuredContent = true)]
  [Description(
    "Saves the cover letter draft on a vacancy; it is shown on the card and prefilled into the \"I applied\" dialog. "
    + "It REPLACES any existing draft (replacedExisting = true tells you one was there: ask the user before overwriting a draft they may have edited). "
    + "Blank text clears the draft (saved = false). Works at any stage; the application's own cover letter is never touched.")]
  public static async Task<CoverLetterDraftResult> SaveCoverLetterDraftAsync(
    VacancyService service,
    [Description("A vacancy id (from search_vacancies or ingest_vacancy).")] Guid id,
    [Description("The full cover letter text.")] string? text,
    CancellationToken cancellationToken = default)
  {
    try
    {
      return await service.SaveCoverLetterDraftAsync(id, text, cancellationToken);
    }
    catch (KeyNotFoundException)
    {
      throw new McpException($"Vacancy {id} was not found.");
    }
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
    "Returns the full card of a vacancy: description, notes, the cover letter draft, track matches with scores and rationales, "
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
  [Description(
    "Records how well a vacancy fits a track: a score from 0 to 100 and a short rationale, marked as given by AI. "
    + "Calling it again for the same vacancy and track replaces the score and rationale. "
    + "If the vacancy is not matched to the track yet, the match is created (created = true); a disabled track or a track whose role "
    + "does not fit the vacancy is refused. Track ids come from get_search_context.")]
  public static Task<VacancyMatchResult> SetMatchAsync(
    VacancyService service,
    [Description("A vacancy id.")] Guid vacancyId,
    [Description("A track id (from get_search_context).")] Guid trackId,
    [Description("The fit, 0 (none) to 100 (perfect).")] int score,
    [Description("Why this score: what fits and what does not, in a few sentences.")] string rationale,
    CancellationToken cancellationToken = default)
  {
    return CallForVacancyAsync(vacancyId, () => service.SetMatchAsync(vacancyId, trackId, score, rationale, cancellationToken));
  }

  [McpServerTool(Name = "move_vacancy", Destructive = false, UseStructuredContent = true)]
  [Description(
    "Moves a vacancy to another stage by the same rules as the app; every move writes a timeline event. "
    + "Moving to Applied is refused: the user does that in the app with the \"I applied\" dialog. "
    + "Dismissed requires dismissReason, Closed requires outcome. From Inbox (or Dismissed) to Targeted, the vacancy's existing track matches are used "
    + "unless trackIds is given, which replaces them; at least one track is required. Closed can be reopened to Interviewing.")]
  public static Task<VacancyMoveResult> MoveVacancyAsync(
    VacancyService service,
    [Description("A vacancy id.")] Guid vacancyId,
    [Description("The target stage.")] VacancyStage stage,
    [Description("Required when closing.")] ApplicationOutcome? outcome = null,
    [Description("Required when dismissing.")] DismissReason? dismissReason = null,
    [Description("A note for the timeline when dismissing.")] string? comment = null,
    [Description("Track ids to match when moving from Inbox or Dismissed onto the board.")] Guid[]? trackIds = null,
    CancellationToken cancellationToken = default)
  {
    var input = new VacancyMoveInput(stage, outcome, dismissReason, comment, trackIds);
    return CallForVacancyAsync(vacancyId, () => service.MoveVacancyAsync(vacancyId, input, cancellationToken));
  }

  [McpServerTool(Name = "add_event", Destructive = false, UseStructuredContent = true)]
  [Description(
    "Adds an event to the timeline of a vacancy, for example a screening invitation. "
    + "Allowed types: Screening, TechInterview and TestTask (the vacancy must already have an application) and Note (always). "
    + "Stage changes, Rejected and Offer are written by move_vacancy and not accepted here. "
    + "The date cannot be earlier than the day the vacancy was found. "
    + "To record a meeting (Screening, TechInterview or TestTask only), pass occurredAt as the meeting start and meetingEnd as its end, both in UTC, "
    + "after creating the event in Google Calendar: put its id in calendarEventId and its link in calendarEventUrl. "
    + "timeZone is the IANA zone the meeting was planned in (omitted: the profile's zone); callUrl is the video call link. "
    + "The other meeting fields are accepted only together with meetingEnd. A meeting never changes the vacancy stage.")]
  public static Task<TimelineItem> AddEventAsync(
    VacancyService service,
    TimeProvider timeProvider,
    [Description("A vacancy id.")] Guid vacancyId,
    ApplicationEventType type,
    [Description("When it happened, in UTC. Omitted: now. For a meeting, its start.")] DateTime? occurredAt = null,
    string? note = null,
    [Description("The meeting end, in UTC. Makes the event a meeting.")] DateTime? meetingEnd = null,
    [Description("IANA time zone of the meeting, for example \"Europe/Belgrade\".")] string? timeZone = null,
    [Description("Link to the video call.")] string? callUrl = null,
    [Description("Id of the Google Calendar event.")] string? calendarEventId = null,
    [Description("Link to the Google Calendar event.")] string? calendarEventUrl = null,
    CancellationToken cancellationToken = default)
  {
    var at = occurredAt is { } given ? ToUtc(given) : timeProvider.GetUtcNow().UtcDateTime;
    var hasMeetingFields = new[] { timeZone, callUrl, calendarEventId, calendarEventUrl }.Any(value => !string.IsNullOrWhiteSpace(value));
    if (meetingEnd is null && hasMeetingFields)
    {
      throw new McpException("timeZone, callUrl, calendarEventId and calendarEventUrl need meetingEnd: pass the end of the meeting.");
    }

    if (meetingEnd is not null && occurredAt is null)
    {
      throw new McpException("A meeting needs occurredAt: pass its start in UTC.");
    }

    var meeting = meetingEnd is { } end ? new MeetingInput(ToUtc(end), timeZone, callUrl, calendarEventId, calendarEventUrl) : null;
    return CallForVacancyAsync(vacancyId, () => service.AddEventAsync(vacancyId, new VacancyEventInput(type, at, note, meeting), cancellationToken));
  }

  private static DateTime ToUtc(DateTime value)
  {
    return value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
  }

  private static async Task<T> CallForVacancyAsync<T>(Guid vacancyId, Func<Task<T>> call)
  {
    try
    {
      return await McpValidation.ReportingValidationAsync(call);
    }
    catch (KeyNotFoundException)
    {
      throw new McpException($"Vacancy {vacancyId} was not found.");
    }
  }
}
