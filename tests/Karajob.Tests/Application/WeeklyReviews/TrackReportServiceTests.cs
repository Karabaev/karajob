using Karajob.Application.Tracks;
using Karajob.Application.WeeklyReviews;
using Karajob.Domain.Tracks;
using Karajob.Infrastructure.Persistence;
using Karajob.Infrastructure.Users;
using Karajob.Tests.Application.Tracks;

namespace Karajob.Tests.Application.WeeklyReviews;

public class TrackReportServiceTests : TrackDecisionServiceFixture
{
  private TrackReportService Reports => ReportsFor(SeedData.OwnerId);

  private TrackReportService ReportsFor(Guid userId, TimeZoneInfo? timeZone = null)
  {
    return new TrackReportService(
      new TestDbContextFactory(Database, userId),
      new FixedCurrentUser(userId, timeZone),
      Clock,
      TestDbContextFactory.CreateTrackMetricsService(Database, userId, Clock, timeZone),
      DecisionsFor(userId, timeZone));
  }

  [Fact]
  public async Task GetAsync_NoTracks_ReturnsEmptyReportWithActivity()
  {
    var report = await Reports.GetAsync();

    Assert.Empty(report.Tracks);
    Assert.Empty(report.Drafts);
    Assert.Equal(0, report.ActiveCount);
    Assert.Equal(await Metrics.GetActivityAsync(), report.Activity);
  }

  [Fact]
  public async Task GetAsync_WithApplications_ActivityMatchesMetricsService()
  {
    await UpdateGoalAsync(weeklyApplicationTarget: 7);
    var trackId = await CreateActiveAsync();
    await ApplyAsync(trackId, Utc(11, 10, 12));
    await ApplyAsync(trackId, Utc(11, 11, 12));

    var report = await Reports.GetAsync();

    Assert.Equal(await Metrics.GetActivityAsync(), report.Activity);
    Assert.Equal(2, report.Activity.Applications);
    Assert.Equal(7, report.Activity.WeeklyTarget);
  }

  [Fact]
  public async Task GetAsync_TrackWithData_ReviewMatchesDecisionService()
  {
    await UpdateGoalAsync(minSampleSize: 4, conversionThresholdPermille: 100);
    var trackId = await CreateActiveAsync();
    await ApplyMaturedAsync(trackId, total: 5, positive: 2);
    await CreateMarketVacanciesAsync(trackId, 3);
    await Decisions.SaveCheckInAsync(trackId, CheckIn(PreviousWeek, 2, 2));
    await Decisions.SaveCheckInAsync(trackId, CheckIn(CurrentWeek, 1, 2));

    var report = await Reports.GetAsync();

    var track = Assert.Single(report.Tracks);
    Assert.Equal(await Decisions.GetReviewAsync(trackId), track.Review);
    Assert.Equal(3, track.Review.Metrics.Market.VacanciesThisWeek);
    Assert.Equal(2, track.Review.Metrics.Conversion.Positive);
    Assert.Equal(5, track.Review.Metrics.Conversion.Matured);
    Assert.NotNull(track.Review.Metrics.Conversion.Interval);
    Assert.False(track.Review.Metrics.Conversion.IsInsufficientData);
    Assert.True(track.Review.WellBeing.IsLow);
  }

  [Fact]
  public async Task GetAsync_SmallSample_ReviewReportsInsufficientData()
  {
    var trackId = await CreateActiveAsync();
    await ApplyMaturedAsync(trackId, total: 2, positive: 1);

    var report = await Reports.GetAsync();

    var track = Assert.Single(report.Tracks);
    Assert.True(track.Review.Metrics.Conversion.IsInsufficientData);
    Assert.Equal(await Decisions.GetReviewAsync(trackId), track.Review);
  }

  [Fact]
  public async Task GetAsync_SeveralTracks_EachGetsItsOwnReview()
  {
    var first = await CreateActiveAsync("First");
    var second = await CreateActiveAsync("Second");
    await CreateMarketVacanciesAsync(first, 1);
    await CreateMarketVacanciesAsync(second, 4);

    var report = await Reports.GetAsync();

    Assert.Equal(await Decisions.GetReviewAsync(first), report.Tracks.Single(t => t.TrackId == first).Review);
    Assert.Equal(await Decisions.GetReviewAsync(second), report.Tracks.Single(t => t.TrackId == second).Review);
  }

  [Fact]
  public async Task GetAsync_NoTrackId_ListsOnlyActiveAndExpanded()
  {
    var active = await CreateActiveAsync("Active one");
    var expanded = await CreateActiveAsync("Expanded one", status: TrackStatus.Expanded);
    await CreateActiveAsync("Paused one", status: TrackStatus.Paused);
    await CreateActiveAsync("Disabled one", status: TrackStatus.Disabled);
    await CreateTrackAsync("Draft one");

    var report = await Reports.GetAsync();

    Assert.Equal([active, expanded], report.Tracks.Select(t => t.TrackId));
    Assert.Equal([TrackStatus.Active, TrackStatus.Expanded], report.Tracks.Select(t => t.Status));
    Assert.Equal(["Active one", "Expanded one"], report.Tracks.Select(t => t.Name));
    Assert.Equal(2, report.ActiveCount);
  }

  [Fact]
  public async Task GetAsync_NoTrackId_OrdersByNameIgnoringCase()
  {
    await CreateActiveAsync("gamma");
    await CreateActiveAsync("beta");
    await CreateActiveAsync("Delta");
    await CreateActiveAsync("Alpha");

    var report = await Reports.GetAsync();

    Assert.Equal(["Alpha", "beta", "Delta", "gamma"], report.Tracks.Select(t => t.Name));
  }

  [Theory]
  [InlineData(TrackStatus.Active)]
  [InlineData(TrackStatus.Expanded)]
  [InlineData(TrackStatus.Draft)]
  [InlineData(TrackStatus.Paused)]
  [InlineData(TrackStatus.Disabled)]
  public async Task GetAsync_TrackId_ReturnsOnlyThatTrackWhateverItsStatus(TrackStatus status)
  {
    var trackId = await CreateActiveAsync("Wanted", status: status);
    await CreateActiveAsync("Other");

    var report = await Reports.GetAsync(trackId);

    var track = Assert.Single(report.Tracks);
    Assert.Equal(trackId, track.TrackId);
    Assert.Equal("Wanted", track.Name);
    Assert.Equal(status, track.Status);
    Assert.Equal(await Decisions.GetReviewAsync(trackId), track.Review);
  }

  [Fact]
  public async Task GetAsync_TrackId_ActiveCountAndDraftsStillCoverTheWholeProfile()
  {
    var paused = await CreateActiveAsync("Paused one", status: TrackStatus.Paused);
    await CreateActiveAsync("Active one");
    await CreateActiveAsync("Expanded one", status: TrackStatus.Expanded);
    var draft = await CreateTrackAsync("Draft one");

    var report = await Reports.GetAsync(paused);

    Assert.Equal(2, report.ActiveCount);
    Assert.Equal(new DraftOption(draft, "Draft one"), Assert.Single(report.Drafts));
  }

  [Fact]
  public async Task GetAsync_NoTrackId_DraftsOrderedByName()
  {
    var second = await CreateTrackAsync("beta draft");
    var third = await CreateTrackAsync("Gamma draft");
    var first = await CreateTrackAsync("Alpha draft");
    await CreateActiveAsync("Active one");

    var report = await Reports.GetAsync();

    Assert.Equal(
      [new DraftOption(first, "Alpha draft"), new DraftOption(second, "beta draft"), new DraftOption(third, "Gamma draft")],
      report.Drafts);
  }

  [Fact]
  public async Task GetAsync_UnknownTrackId_ThrowsKeyNotFound()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() => Reports.GetAsync(Guid.NewGuid()));
  }

  [Fact]
  public async Task GetAsync_TrackOfAnotherProfile_ThrowsKeyNotFound()
  {
    var other = await CreateProfileAsync();
    var foreign = await CreateActiveAsync("Foreign", other);

    await Assert.ThrowsAsync<KeyNotFoundException>(() => Reports.GetAsync(foreign));
  }

  [Fact]
  public async Task GetAsync_NoCheckIns_NotCheckedInAndNoLatest()
  {
    await CreateActiveAsync();

    var track = Assert.Single((await Reports.GetAsync()).Tracks);

    Assert.False(track.CheckedInThisWeek);
    Assert.Null(track.LatestCheckIn);
    Assert.Null(track.LatestDecision);
  }

  [Fact]
  public async Task GetAsync_CheckInThisWeek_IsCheckedInAndReturnsIt()
  {
    var trackId = await CreateActiveAsync();
    var saved = await Decisions.SaveCheckInAsync(trackId, CheckIn(CurrentWeek, 4, 5, "good"));

    var track = Assert.Single((await Reports.GetAsync()).Tracks);

    Assert.True(track.CheckedInThisWeek);
    Assert.Equal(saved, track.LatestCheckIn);
  }

  [Fact]
  public async Task GetAsync_OnlyOlderCheckIns_NotCheckedInAndReturnsLatestWeek()
  {
    var trackId = await CreateActiveAsync();
    var latest = await Decisions.SaveCheckInAsync(trackId, CheckIn(PreviousWeek, 4, 4));
    await Decisions.SaveCheckInAsync(trackId, CheckIn(TwoWeeksAgo, 1, 1));

    var track = Assert.Single((await Reports.GetAsync()).Tracks);

    Assert.False(track.CheckedInThisWeek);
    Assert.Equal(latest, track.LatestCheckIn);
  }

  [Fact]
  public async Task GetAsync_ProfileZoneAlreadyInNextWeek_PreviousUtcWeekCheckInDoesNotCount()
  {
    var trackId = await CreateActiveAsync();
    await Decisions.SaveCheckInAsync(trackId, CheckIn(CurrentWeek));
    Clock.UtcNow = Utc(11, 15, 23);
    var auckland = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");

    var inUtc = Assert.Single((await Reports.GetAsync()).Tracks);
    var inAuckland = Assert.Single((await ReportsFor(SeedData.OwnerId, auckland).GetAsync()).Tracks);

    Assert.True(inUtc.CheckedInThisWeek);
    Assert.False(inAuckland.CheckedInThisWeek);
  }

  [Fact]
  public async Task GetAsync_SeveralDecisions_ReturnsMostRecent()
  {
    var trackId = await CreateActiveAsync();
    Clock.UtcNow = Now.AddDays(-10);
    await Decisions.RecordDecisionAsync(trackId, Decision(TrackDecisionKind.Continue, reason: "older"));
    Clock.UtcNow = Now;
    var latest = await Decisions.RecordDecisionAsync(trackId, Decision(TrackDecisionKind.Expand, changes: "newer"));

    var track = Assert.Single((await Reports.GetAsync()).Tracks);

    Assert.Equal(latest.Decision, track.LatestDecision);
  }

  [Fact]
  public async Task GetAsync_SeveralTracks_CheckInAndDecisionStayWithTheirTrack()
  {
    var first = await CreateActiveAsync("First");
    await CreateActiveAsync("Second");
    await Decisions.SaveCheckInAsync(first, CheckIn(CurrentWeek));
    await Decisions.RecordDecisionAsync(first, Decision(TrackDecisionKind.Continue));

    var report = await Reports.GetAsync();

    var second = report.Tracks.Single(t => t.Name == "Second");
    Assert.False(second.CheckedInThisWeek);
    Assert.Null(second.LatestCheckIn);
    Assert.Null(second.LatestDecision);
  }

  [Fact]
  public async Task GetAsync_AnotherProfilesData_NeverAppears()
  {
    var mine = await CreateActiveAsync("Mine");
    var other = await CreateProfileAsync();
    var foreign = await CreateActiveAsync("Foreign", other);
    await CreateTrackAsync("Foreign draft", other);
    await DecisionsFor(other).SaveCheckInAsync(foreign, CheckIn(CurrentWeek));
    await DecisionsFor(other).RecordDecisionAsync(foreign, Decision(TrackDecisionKind.Continue));
    await ApplyAsync(foreign, Utc(11, 10, 12), other);

    var report = await Reports.GetAsync();

    var track = Assert.Single(report.Tracks);
    Assert.Equal(mine, track.TrackId);
    Assert.Equal(1, report.ActiveCount);
    Assert.Empty(report.Drafts);
    Assert.Equal(0, report.Activity.Applications);
    Assert.False(track.CheckedInThisWeek);
    Assert.Null(track.LatestCheckIn);
    Assert.Null(track.LatestDecision);
  }
}
