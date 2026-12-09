using Karajob.Domain.Applications;
using Karajob.Domain.Vacancies;

namespace Karajob.Tests.Domain.Applications;

public class ApplicationEventTests
{
  private static readonly DateTime Now = new(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);

  [Fact]
  public void Ctor_StageChanged_SetsAllFields()
  {
    var userId = Guid.NewGuid();
    var vacancyId = Guid.NewGuid();

    var evt = new ApplicationEvent(
      userId, vacancyId, ApplicationEventType.StageChanged, Now, VacancyStage.Inbox, VacancyStage.Targeted, "moved");

    Assert.NotEqual(Guid.Empty, evt.Id);
    Assert.Equal(userId, evt.UserId);
    Assert.Equal(vacancyId, evt.VacancyId);
    Assert.Equal(ApplicationEventType.StageChanged, evt.Type);
    Assert.Equal(Now, evt.OccurredAt);
    Assert.Equal(VacancyStage.Inbox, evt.FromStage);
    Assert.Equal(VacancyStage.Targeted, evt.ToStage);
    Assert.Equal("moved", evt.Note);
  }

  [Fact]
  public void Ctor_StageChangedWithoutToStage_Throws()
  {
    Assert.ThrowsAny<ArgumentException>(() =>
      new ApplicationEvent(
        Guid.NewGuid(), Guid.NewGuid(), ApplicationEventType.StageChanged, Now, VacancyStage.Inbox, null, null));
  }

  [Fact]
  public void Ctor_StageChangedToSameStage_Throws()
  {
    Assert.ThrowsAny<ArgumentException>(() =>
      new ApplicationEvent(
        Guid.NewGuid(), Guid.NewGuid(), ApplicationEventType.StageChanged, Now, VacancyStage.Targeted, VacancyStage.Targeted, null));
  }

  [Theory]
  [InlineData(VacancyStage.Applied, null)]
  [InlineData(null, VacancyStage.Interviewing)]
  public void Ctor_NonStageEventWithStages_Throws(VacancyStage? fromStage, VacancyStage? toStage)
  {
    Assert.ThrowsAny<ArgumentException>(() =>
      new ApplicationEvent(
        Guid.NewGuid(), Guid.NewGuid(), ApplicationEventType.Screening, Now, fromStage, toStage, null));
  }

  [Fact]
  public void Ctor_NoteWithoutStages_Succeeds()
  {
    var evt = new ApplicationEvent(
      Guid.NewGuid(), Guid.NewGuid(), ApplicationEventType.Note, Now, null, null, "call scheduled");

    Assert.Null(evt.FromStage);
    Assert.Null(evt.ToStage);
    Assert.Equal("call scheduled", evt.Note);
  }

  [Fact]
  public void Ctor_EmptyUserId_Throws()
  {
    Assert.ThrowsAny<ArgumentException>(() =>
      new ApplicationEvent(Guid.Empty, Guid.NewGuid(), ApplicationEventType.Note, Now, null, null, null));
  }

  [Fact]
  public void Ctor_EmptyVacancyId_Throws()
  {
    Assert.ThrowsAny<ArgumentException>(() =>
      new ApplicationEvent(Guid.NewGuid(), Guid.Empty, ApplicationEventType.Note, Now, null, null, null));
  }

  [Theory]
  [InlineData(DateTimeKind.Local)]
  [InlineData(DateTimeKind.Unspecified)]
  public void Ctor_NonUtcOccurredAt_Throws(DateTimeKind kind)
  {
    Assert.ThrowsAny<ArgumentException>(() =>
      new ApplicationEvent(
        Guid.NewGuid(), Guid.NewGuid(), ApplicationEventType.Note, new DateTime(2026, 11, 12, 10, 0, 0, kind),
        null, null, null));
  }

  private static ApplicationEvent Meeting(
    MeetingDetails? meeting,
    ApplicationEventType type = ApplicationEventType.Screening,
    DateTime? at = null)
  {
    return new ApplicationEvent(Guid.NewGuid(), Guid.NewGuid(), type, at ?? Now, null, null, null, meeting);
  }

  private static MeetingDetails Details(
    DateTime? end = null,
    string zone = "Europe/Belgrade",
    string? callUrl = null,
    string? calendarEventId = null,
    string? calendarEventUrl = null)
  {
    return new MeetingDetails(end ?? Now.AddHours(1), zone, callUrl, calendarEventId, calendarEventUrl);
  }

  [Fact]
  public void Ctor_WithoutMeeting_IsNotMeetingAndFieldsAreNull()
  {
    var evt = Meeting(null);

    Assert.False(evt.IsMeeting);
    Assert.Null(evt.MeetingEndUtc);
    Assert.Null(evt.MeetingTimeZoneId);
    Assert.Null(evt.MeetingCallUrl);
    Assert.Null(evt.CalendarEventId);
    Assert.Null(evt.CalendarEventUrl);
  }

  [Theory]
  [InlineData(ApplicationEventType.Screening)]
  [InlineData(ApplicationEventType.TechInterview)]
  [InlineData(ApplicationEventType.TestTask)]
  public void Ctor_MeetingOnMeetingType_SetsAllFields(ApplicationEventType type)
  {
    var end = Now.AddMinutes(45);

    var evt = Meeting(
      Details(end, "Europe/Belgrade", "https://meet.example.com/abc", "cal-1", "https://calendar.example.com/e/1"), type);

    Assert.True(evt.IsMeeting);
    Assert.Equal(Now, evt.OccurredAt);
    Assert.Equal(end, evt.MeetingEndUtc);
    Assert.Equal("Europe/Belgrade", evt.MeetingTimeZoneId);
    Assert.Equal("https://meet.example.com/abc", evt.MeetingCallUrl);
    Assert.Equal("cal-1", evt.CalendarEventId);
    Assert.Equal("https://calendar.example.com/e/1", evt.CalendarEventUrl);
  }

  [Fact]
  public void Ctor_MeetingWithOnlyRequiredFields_OptionalFieldsAreNull()
  {
    var evt = Meeting(Details());

    Assert.True(evt.IsMeeting);
    Assert.Null(evt.MeetingCallUrl);
    Assert.Null(evt.CalendarEventId);
    Assert.Null(evt.CalendarEventUrl);
  }

  [Theory]
  [InlineData(ApplicationEventType.Note)]
  [InlineData(ApplicationEventType.Rejected)]
  [InlineData(ApplicationEventType.Offer)]
  public void Ctor_MeetingOnNonMeetingType_Throws(ApplicationEventType type)
  {
    Assert.ThrowsAny<ArgumentException>(() => Meeting(Details(), type));
  }

  [Fact]
  public void Ctor_MeetingOnStageChanged_Throws()
  {
    Assert.ThrowsAny<ArgumentException>(() =>
      new ApplicationEvent(
        Guid.NewGuid(), Guid.NewGuid(), ApplicationEventType.StageChanged, Now, VacancyStage.Inbox, VacancyStage.Targeted, null, Details()));
  }

  [Fact]
  public void Ctor_MeetingEndEqualToStart_Throws()
  {
    Assert.ThrowsAny<ArgumentException>(() => Meeting(Details(Now)));
  }

  [Fact]
  public void Ctor_MeetingEndBeforeStart_Throws()
  {
    Assert.ThrowsAny<ArgumentException>(() => Meeting(Details(Now.AddMinutes(-1))));
  }

  [Theory]
  [InlineData(DateTimeKind.Local)]
  [InlineData(DateTimeKind.Unspecified)]
  public void Ctor_MeetingEndNotUtc_Throws(DateTimeKind kind)
  {
    var end = DateTime.SpecifyKind(Now.AddHours(1), kind);

    Assert.ThrowsAny<ArgumentException>(() => Meeting(Details(end)));
  }

  [Fact]
  public void Ctor_MeetingStartInTheFuture_IsAllowed()
  {
    var start = new DateTime(2099, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    var evt = Meeting(Details(start.AddHours(1)), at: start);

    Assert.True(evt.IsMeeting);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("Mars/Olympus_Mons")]
  public void Ctor_MeetingInvalidTimeZone_Throws(string zone)
  {
    Assert.ThrowsAny<ArgumentException>(() => Meeting(Details(zone: zone)));
  }

  [Fact]
  public void Ctor_MeetingTimeZoneWithSpaces_IsTrimmedAndNormalized()
  {
    var evt = Meeting(Details(zone: "  Europe/Belgrade  "));

    Assert.Equal("Europe/Belgrade", evt.MeetingTimeZoneId);
  }

  [Fact]
  public void Ctor_MeetingWindowsTimeZoneId_IsStoredAsIanaId()
  {
    var evt = Meeting(Details(zone: "Central European Standard Time"));

    Assert.Contains('/', evt.MeetingTimeZoneId!);
  }

  [Theory]
  [InlineData("not a url")]
  [InlineData("/relative/path")]
  [InlineData("ftp://example.com/room")]
  [InlineData("mailto:hr@example.com")]
  public void Ctor_MeetingInvalidCallUrl_Throws(string url)
  {
    Assert.ThrowsAny<ArgumentException>(() => Meeting(Details(callUrl: url)));
  }

  [Theory]
  [InlineData("not a url")]
  [InlineData("ftp://example.com/event")]
  public void Ctor_MeetingInvalidCalendarEventUrl_Throws(string url)
  {
    Assert.ThrowsAny<ArgumentException>(() => Meeting(Details(calendarEventUrl: url)));
  }

  [Theory]
  [InlineData("http://example.com/room")]
  [InlineData("https://example.com/room")]
  public void Ctor_MeetingHttpAndHttpsUrls_AreAccepted(string url)
  {
    var evt = Meeting(Details(callUrl: url, calendarEventUrl: url));

    Assert.Equal(url, evt.MeetingCallUrl);
    Assert.Equal(url, evt.CalendarEventUrl);
  }

  [Fact]
  public void Ctor_MeetingBlankOptionalFields_BecomeNull()
  {
    var evt = Meeting(Details(callUrl: "  ", calendarEventId: "", calendarEventUrl: "\t"));

    Assert.Null(evt.MeetingCallUrl);
    Assert.Null(evt.CalendarEventId);
    Assert.Null(evt.CalendarEventUrl);
  }

  [Fact]
  public void Ctor_MeetingOptionalFieldsWithSpaces_AreTrimmed()
  {
    var evt = Meeting(Details(
      callUrl: "  https://meet.example.com/abc ", calendarEventId: " cal-1 ", calendarEventUrl: " https://calendar.example.com/e/1 "));

    Assert.Equal("https://meet.example.com/abc", evt.MeetingCallUrl);
    Assert.Equal("cal-1", evt.CalendarEventId);
    Assert.Equal("https://calendar.example.com/e/1", evt.CalendarEventUrl);
  }
}
