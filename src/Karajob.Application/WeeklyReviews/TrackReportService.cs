using Karajob.Application.Metrics;
using Karajob.Application.Persistence;
using Karajob.Application.Tracks;
using Karajob.Application.Users;
using Karajob.Domain.Tracks;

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
  public Task<TrackReportSet> GetAsync(Guid? trackId = null, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
