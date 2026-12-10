using Karajob.Application.Metrics;
using Karajob.Application.Persistence;
using Karajob.Application.Tracks;
using Karajob.Application.Users;
using Karajob.Domain.Metrics;
using Karajob.Domain.Tracks;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Application.WeeklyReviews;

public record TrackReportSet(
  ProfileActivity Activity,
  int ActiveCount,
  IReadOnlyList<DraftOption> Drafts,
  IReadOnlyList<TrackReport> Tracks);

public record TrackReport(
  Guid TrackId,
  string Name,
  TrackStatus Status,
  TrackReview Review,
  bool CheckedInThisWeek,
  CheckInDetails? LatestCheckIn,
  DecisionDetails? LatestDecision);

public class TrackReportService(
  IKarajobDbContextFactory dbContextFactory,
  ICurrentUser currentUser,
  TimeProvider timeProvider,
  TrackMetricsService metricsService,
  TrackDecisionService decisionService)
{
  public async Task<TrackReportSet> GetAsync(Guid? trackId = null, CancellationToken cancellationToken = default)
  {
    var now = timeProvider.GetUtcNow().UtcDateTime;
    var currentWeek = CalendarWeek.Containing(now, currentUser.TimeZone).FirstDay;

    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var tracks = await db.Tracks.AsNoTracking()
      .Select(t => new { t.Id, t.Name, t.Status })
      .ToListAsync(cancellationToken);
    var byName = tracks.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToList();
    var selected = byName
      .Where(t => trackId is null ? ActiveTracksRule.IsActive(t.Status) : t.Id == trackId)
      .ToList();
    if (trackId is not null && selected.Count == 0) throw new KeyNotFoundException($"Track {trackId} was not found.");

    var reports = new List<TrackReport>();
    foreach (var track in selected)
    {
      var review = await decisionService.GetReviewAsync(track.Id, cancellationToken);
      var checkIns = await decisionService.ListCheckInsAsync(track.Id, cancellationToken);
      var decisions = await decisionService.ListDecisionsAsync(track.Id, cancellationToken);
      reports.Add(new TrackReport(
        track.Id,
        track.Name,
        track.Status,
        review,
        checkIns.Any(c => c.Week == currentWeek),
        checkIns.FirstOrDefault(),
        decisions.FirstOrDefault()));
    }

    var activity = await metricsService.GetActivityAsync(now, cancellationToken);
    var drafts = byName
      .Where(t => t.Status == TrackStatus.Draft)
      .Select(t => new DraftOption(t.Id, t.Name))
      .ToList();
    return new TrackReportSet(activity, byName.Count(t => ActiveTracksRule.IsActive(t.Status)), drafts, reports);
  }
}
