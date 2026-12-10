using System.ComponentModel;
using Karajob.Application.Tracks;
using Karajob.Application.WeeklyReviews;
using Karajob.Domain.Tracks;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Karajob.Web.Mcp;

[McpServerToolType]
public class TrackTools
{
  [McpServerTool(Name = "get_track_report", ReadOnly = true, UseStructuredContent = true)]
  [Description(
    "Returns the Weekly Review report, with the same numbers as the app's dashboard: weekly applications against the goal and, per track, "
    + "the current period's metrics (market this week; conversion as positive of matured applications with a 95% interval; "
    + "InsufficientData means the sample is still too small to judge), well-being from the check-ins, the decision tree hint, "
    + "whether this week has a check-in, and the latest check-in and decision. Without trackId it covers every active track. "
    + "drafts lists the tracks that can be activated when another one is disabled. The hint is advice: the user decides.")]
  public static async Task<TrackReportSet> GetTrackReportAsync(
    TrackReportService service,
    [Description("A track id (from get_search_context). Omitted: all active tracks.")] Guid? trackId = null,
    CancellationToken cancellationToken = default)
  {
    try
    {
      return await service.GetAsync(trackId, cancellationToken);
    }
    catch (KeyNotFoundException) when (trackId is not null)
    {
      throw new McpException($"Track {trackId} was not found.");
    }
  }

  [McpServerTool(Name = "record_checkin", Destructive = true, Idempotent = true, UseStructuredContent = true)]
  [Description(
    "Records the weekly check-in on an active track. Call it only with the scores and words the user gave themselves, "
    + "and only after they confirm; never guess or fill in motivation or confidence. "
    + "There is one check-in per week: recording again replaces the scores (updatedExisting = true), and an omitted note keeps the stored one.")]
  public static Task<CheckInRecordResult> RecordCheckInAsync(
    TrackDecisionService service,
    [Description("A track id.")] Guid trackId,
    [Description("The user's motivation, 1 (lowest) to 5.")] int motivation,
    [Description("The user's confidence, 1 (lowest) to 5.")] int confidence,
    [Description("The user's note, in their words.")] string? note = null,
    [Description("Any day of the week the check-in is for, yyyy-MM-dd. Omitted: today.")] DateOnly? day = null,
    CancellationToken cancellationToken = default)
  {
    var input = new CheckInRecordInput(day, motivation, confidence, note);
    return CallForTrackAsync(trackId, () => service.RecordCheckInAsync(trackId, input, cancellationToken));
  }

  [McpServerTool(Name = "record_decision", Destructive = true, UseStructuredContent = true)]
  [Description(
    "Records the user's decision on an active track with a snapshot of its metrics. Call it only with the decision and reasons "
    + "the user stated themselves, and only after they confirm; you do not decide for them, even when the report has a hint. "
    + "Continue keeps the track as is. Expand requires changes (what was widened) and starts a new metrics period. "
    + "Disable requires a reason and may activate a draft track instead. activeStatus warns when fewer than 2 or more than 3 tracks are active.")]
  public static Task<DecisionResult> RecordDecisionAsync(
    TrackDecisionService service,
    [Description("A track id.")] Guid trackId,
    [Description("The user's decision: Continue, Expand or Disable.")] TrackDecisionKind kind,
    [Description("Why, in the user's words. Required to Disable.")] string? reason = null,
    [Description("What was widened. Required to Expand.")] string? changes = null,
    [Description("Only with Disable: a draft track id (from get_track_report drafts) to activate.")] Guid? activateDraftId = null,
    CancellationToken cancellationToken = default)
  {
    var input = new DecisionInput(kind, reason, changes, activateDraftId);
    return CallForTrackAsync(trackId, () => service.RecordDecisionAsync(trackId, input, cancellationToken));
  }

  private static async Task<T> CallForTrackAsync<T>(Guid trackId, Func<Task<T>> call)
  {
    try
    {
      return await McpValidation.ReportingValidationAsync(call);
    }
    catch (KeyNotFoundException)
    {
      throw new McpException($"Track {trackId} was not found.");
    }
  }
}
