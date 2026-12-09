using Karajob.Application.Common;
using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Vacancies;

public class VacancyServiceEventTests : VacancyServiceFixture
{
  [Fact]
  public async Task FindAsync_WithStageChangesAndManualEvents_TimelineIsNewestFirst()
  {
    var trackId = await CreateTrackAsync();
    var created = await Service.CreateAsync(Input(trackIds: [trackId]));
    await MutateAsync(created.Id, v => v.MoveTo(VacancyStage.Targeted, Now.AddHours(1)));
    await Service.AddEventAsync(created.Id, new VacancyEventInput(ApplicationEventType.Note, Now.AddHours(3), "later"));
    await Service.AddEventAsync(created.Id, new VacancyEventInput(ApplicationEventType.Note, Now.AddHours(2), "middle"));

    var found = await Service.FindAsync(created.Id);

    Assert.Equal(
      [Now.AddHours(3), Now.AddHours(2), Now.AddHours(1)],
      found!.Timeline.Select(t => t.OccurredAt));
    var stageChanged = found.Timeline[2];
    Assert.Equal(ApplicationEventType.StageChanged, stageChanged.Type);
    Assert.Equal(VacancyStage.Inbox, stageChanged.FromStage);
    Assert.Equal(VacancyStage.Targeted, stageChanged.ToStage);
  }

  [Fact]
  public async Task AddEventAsync_NoteOnInboxVacancy_ReturnsItemAndAppearsInTimeline()
  {
    var created = await Service.CreateAsync(Input());
    var at = Now.AddHours(1);

    var item = await Service.AddEventAsync(created.Id, new VacancyEventInput(ApplicationEventType.Note, at, "called HR"));

    Assert.NotEqual(Guid.Empty, item.Id);
    Assert.Equal(ApplicationEventType.Note, item.Type);
    Assert.Equal(at, item.OccurredAt);
    Assert.Equal("called HR", item.Note);
    Assert.Null(item.FromStage);
    Assert.Null(item.ToStage);
    var found = await Service.FindAsync(created.Id);
    Assert.Equal(item, Assert.Single(found!.Timeline));
  }

  [Fact]
  public async Task AddEventAsync_BlankNote_StoredAsNull()
  {
    var created = await Service.CreateAsync(Input());

    var item = await Service.AddEventAsync(created.Id, new VacancyEventInput(ApplicationEventType.Note, Now, "   "));

    Assert.Null(item.Note);
    var found = await Service.FindAsync(created.Id);
    Assert.Null(Assert.Single(found!.Timeline).Note);
  }

  [Fact]
  public async Task AddEventAsync_ScreeningOnAppliedVacancy_Succeeds()
  {
    var trackId = await CreateTrackAsync();
    var created = await Service.CreateAsync(Input(trackIds: [trackId]));
    var (_, cvVersion) = await PersistenceFixtures.AddCvAsync(Database, SeedData.OwnerId);
    await MutateAsync(created.Id, v =>
    {
      v.MoveTo(VacancyStage.Targeted, Now);
      v.Apply(trackId, cvVersion.Id, ApplicationChannel.Website, Now.AddHours(1), null);
    });

    var item = await Service.AddEventAsync(created.Id, new VacancyEventInput(ApplicationEventType.Screening, Now.AddDays(1), null));

    Assert.Equal(ApplicationEventType.Screening, item.Type);
    var found = await Service.FindAsync(created.Id);
    Assert.Equal(VacancyStage.Applied, found!.Stage);
  }

  [Theory]
  [InlineData(ApplicationEventType.Screening)]
  [InlineData(ApplicationEventType.TechInterview)]
  [InlineData(ApplicationEventType.TestTask)]
  public async Task AddEventAsync_InterviewTypeWithoutApplication_FailsWithTypeError(ApplicationEventType type)
  {
    var created = await Service.CreateAsync(Input());

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
      Service.AddEventAsync(created.Id, new VacancyEventInput(type, Now, null)));

    Assert.Contains("Type", ex.Errors.Keys);
    Assert.Empty((await Service.FindAsync(created.Id))!.Timeline);
  }

  [Theory]
  [InlineData(ApplicationEventType.StageChanged)]
  [InlineData(ApplicationEventType.Offer)]
  [InlineData(ApplicationEventType.Rejected)]
  public async Task AddEventAsync_ReservedType_FailsWithTypeError(ApplicationEventType type)
  {
    var created = await Service.CreateAsync(Input());

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
      Service.AddEventAsync(created.Id, new VacancyEventInput(type, Now, null)));

    Assert.Contains("Type", ex.Errors.Keys);
  }

  [Fact]
  public async Task AddEventAsync_NonUtcOccurredAt_ThrowsArgumentExceptionNotValidation()
  {
    var created = await Service.CreateAsync(Input());

    var ex = await Record.ExceptionAsync(() =>
      Service.AddEventAsync(created.Id, new VacancyEventInput(ApplicationEventType.Note, DateTime.SpecifyKind(Now, DateTimeKind.Unspecified), null)));

    Assert.IsType<ArgumentException>(ex);
  }

  [Fact]
  public async Task AddEventAsync_BeforeDiscoveryDay_FailsWithOccurredAtError()
  {
    var created = await Service.CreateAsync(Input());

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
      Service.AddEventAsync(created.Id, new VacancyEventInput(ApplicationEventType.Note, Now.Date.AddSeconds(-1), null)));

    Assert.Contains("OccurredAt", ex.Errors.Keys);
    Assert.Empty((await Service.FindAsync(created.Id))!.Timeline);
  }

  [Fact]
  public async Task AddEventAsync_StartOfDiscoveryDay_Succeeds()
  {
    var created = await Service.CreateAsync(Input());

    var item = await Service.AddEventAsync(created.Id, new VacancyEventInput(ApplicationEventType.Note, Now.Date, null));

    Assert.Equal(Now.Date, item.OccurredAt);
  }

  [Fact]
  public async Task AddEventAsync_UnknownVacancy_Throws()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() =>
      Service.AddEventAsync(Guid.NewGuid(), new VacancyEventInput(ApplicationEventType.Note, Now, null)));
  }

  [Fact]
  public async Task AddEventAsync_AnotherUsersVacancy_Throws()
  {
    var other = await PersistenceFixtures.AddUserAsync(Database);
    var foreign = await ServiceFor(other.Id).CreateAsync(Input());

    await Assert.ThrowsAsync<KeyNotFoundException>(() =>
      Service.AddEventAsync(foreign.Id, new VacancyEventInput(ApplicationEventType.Note, Now, null)));
  }

  [Fact]
  public async Task DeleteEventAsync_ManualEvent_RemovesItFromTimeline()
  {
    var created = await Service.CreateAsync(Input());
    var item = await Service.AddEventAsync(created.Id, new VacancyEventInput(ApplicationEventType.Note, Now, "x"));

    await Service.DeleteEventAsync(created.Id, item.Id);

    Assert.Empty((await Service.FindAsync(created.Id))!.Timeline);
  }

  [Fact]
  public async Task DeleteEventAsync_StageChangedEvent_FailsWithGeneralErrorAndKeepsEvent()
  {
    var trackId = await CreateTrackAsync();
    var created = await Service.CreateAsync(Input(trackIds: [trackId]));
    await MutateAsync(created.Id, v => v.MoveTo(VacancyStage.Targeted, Now));
    var stageChanged = Assert.Single((await Service.FindAsync(created.Id))!.Timeline);

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.DeleteEventAsync(created.Id, stageChanged.Id));

    Assert.Contains("", ex.Errors.Keys);
    Assert.Single((await Service.FindAsync(created.Id))!.Timeline);
  }

  [Fact]
  public async Task DeleteEventAsync_UnknownEvent_Throws()
  {
    var created = await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.DeleteEventAsync(created.Id, Guid.NewGuid()));
  }

  [Fact]
  public async Task DeleteEventAsync_EventOfAnotherVacancy_ThrowsAndKeepsEvent()
  {
    var first = await Service.CreateAsync(Input("https://example.com/jobs/1"));
    var second = await Service.CreateAsync(Input("https://example.com/jobs/2"));
    var item = await Service.AddEventAsync(first.Id, new VacancyEventInput(ApplicationEventType.Note, Now, "x"));

    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.DeleteEventAsync(second.Id, item.Id));

    Assert.Single((await Service.FindAsync(first.Id))!.Timeline);
  }

  [Fact]
  public async Task DeleteEventAsync_UnknownVacancy_Throws()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.DeleteEventAsync(Guid.NewGuid(), Guid.NewGuid()));
  }

  [Fact]
  public async Task AddEventAsync_MoscowLocalMidnightOfDiscoveryDay_Succeeds()
  {
    var service = ServiceFor(SeedData.OwnerId, TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow"));
    var created = await service.CreateAsync(Input());
    var localMidnight = new DateTime(2026, 11, 11, 21, 0, 0, DateTimeKind.Utc);

    await service.AddEventAsync(created.Id, new VacancyEventInput(ApplicationEventType.Note, localMidnight, null));

    Assert.Single((await service.FindAsync(created.Id))!.Timeline);
  }

  [Fact]
  public async Task AddEventAsync_MoscowBeforeLocalDiscoveryDay_FailsWithOccurredAtError()
  {
    var service = ServiceFor(SeedData.OwnerId, TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow"));
    var created = await service.CreateAsync(Input());

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
      service.AddEventAsync(created.Id, new VacancyEventInput(ApplicationEventType.Note, new DateTime(2026, 11, 11, 20, 59, 59, DateTimeKind.Utc), null)));

    Assert.Contains("OccurredAt", ex.Errors.Keys);
  }

  private async Task<Guid> CreateAppliedAsync()
  {
    var trackId = await CreateTrackAsync();
    return await CreateOnBoardAsync(VacancyStage.Applied, trackId, DefaultUrl);
  }

  private static VacancyEventInput MeetingEvent(
    MeetingInput meeting,
    ApplicationEventType type = ApplicationEventType.Screening,
    DateTime? at = null)
  {
    return new VacancyEventInput(type, at ?? Now.AddDays(1), "call", meeting);
  }

  [Fact]
  public async Task AddEventAsync_MeetingWithAllFields_ReturnsMeetingItem()
  {
    var id = await CreateAppliedAsync();
    var start = Now.AddDays(1);

    var item = await Service.AddEventAsync(id, MeetingEvent(new MeetingInput(
      start.AddMinutes(45), "Europe/Belgrade", "https://meet.example.com/abc", "cal-1", "https://calendar.example.com/e/1"), at: start));

    Assert.Equal(ApplicationEventType.Screening, item.Type);
    Assert.Equal(start, item.OccurredAt);
    Assert.Equal(
      new MeetingItem(start.AddMinutes(45), "Europe/Belgrade", "https://meet.example.com/abc", "cal-1", "https://calendar.example.com/e/1"),
      item.Meeting);
  }

  [Fact]
  public async Task AddEventAsync_MeetingWithAllFields_AppearsInVacancyTimelineAfterReload()
  {
    var id = await CreateAppliedAsync();
    var start = Now.AddDays(1);
    var item = await Service.AddEventAsync(id, MeetingEvent(new MeetingInput(
      start.AddHours(1), "Europe/Belgrade", "https://meet.example.com/abc", "cal-1", "https://calendar.example.com/e/1"), at: start));

    var found = await Service.FindAsync(id);

    var stored = Assert.Single(found!.Timeline, t => t.Id == item.Id);
    Assert.Equal(item, stored);
    Assert.NotNull(stored.Meeting);
  }

  [Fact]
  public async Task AddEventAsync_MeetingWithAllFields_AppearsInReadServiceCardTimeline()
  {
    var id = await CreateAppliedAsync();
    var start = Now.AddDays(1);
    var item = await Service.AddEventAsync(id, MeetingEvent(new MeetingInput(
      start.AddHours(1), "Europe/Belgrade", "https://meet.example.com/abc", "cal-1", "https://calendar.example.com/e/1"), at: start));
    var reads = TestDbContextFactory.CreateVacancyReadService(Database, SeedData.OwnerId);

    var card = await reads.FindAsync(id);

    var stored = Assert.Single(card!.Timeline, t => t.Id == item.Id);
    Assert.Equal(item.Meeting, stored.Meeting);
    Assert.NotNull(stored.Meeting);
  }

  [Fact]
  public async Task AddEventAsync_NoteWithoutMeeting_ItemHasNoMeeting()
  {
    var id = await CreateAppliedAsync();

    var item = await Service.AddEventAsync(id, new VacancyEventInput(ApplicationEventType.Note, Now.AddHours(1), "text"));

    Assert.Null(item.Meeting);
  }

  [Fact]
  public async Task AddEventAsync_MeetingOnlyEnd_OptionalFieldsAreNullAndZoneIsUserZone()
  {
    var id = await CreateAppliedAsync();

    var item = await Service.AddEventAsync(id, MeetingEvent(new MeetingInput(Now.AddDays(1).AddHours(1))));

    Assert.NotNull(item.Meeting);
    Assert.Equal("UTC", item.Meeting.TimeZoneId);
    Assert.Null(item.Meeting.CallUrl);
    Assert.Null(item.Meeting.CalendarEventId);
    Assert.Null(item.Meeting.CalendarEventUrl);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task AddEventAsync_MeetingWithoutTimeZone_UsesCurrentUserTimeZone(string? zone)
  {
    var id = await CreateAppliedAsync();
    var tokyoService = TestDbContextFactory.CreateVacancyService(
      Database, SeedData.OwnerId, Clock, null, TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo"));

    var item = await tokyoService.AddEventAsync(id, MeetingEvent(new MeetingInput(Now.AddDays(1).AddHours(1), zone)));

    Assert.Equal("Asia/Tokyo", item.Meeting!.TimeZoneId);
  }

  [Fact]
  public async Task AddEventAsync_MeetingWithExplicitTimeZone_KeepsItInsteadOfUserZone()
  {
    var id = await CreateAppliedAsync();
    var tokyoService = TestDbContextFactory.CreateVacancyService(
      Database, SeedData.OwnerId, Clock, null, TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo"));

    var item = await tokyoService.AddEventAsync(id, MeetingEvent(new MeetingInput(Now.AddDays(1).AddHours(1), "Europe/Belgrade")));

    Assert.Equal("Europe/Belgrade", item.Meeting!.TimeZoneId);
  }

  [Fact]
  public async Task AddEventAsync_MeetingBlankOptionalStrings_StoredAsNull()
  {
    var id = await CreateAppliedAsync();

    var item = await Service.AddEventAsync(id, MeetingEvent(new MeetingInput(Now.AddDays(1).AddHours(1), "UTC", " ", "", "  ")));

    var found = await Service.FindAsync(id);
    var stored = Assert.Single(found!.Timeline, t => t.Id == item.Id).Meeting!;
    Assert.Null(stored.CallUrl);
    Assert.Null(stored.CalendarEventId);
    Assert.Null(stored.CalendarEventUrl);
  }

  [Fact]
  public async Task AddEventAsync_MeetingOnAppliedVacancy_DoesNotChangeStage()
  {
    var id = await CreateAppliedAsync();

    await Service.AddEventAsync(id, MeetingEvent(new MeetingInput(Now.AddDays(1).AddHours(1))));

    var found = await Service.FindAsync(id);
    Assert.Equal(VacancyStage.Applied, found!.Stage);
  }

  [Fact]
  public async Task AddEventAsync_MeetingInTheFuture_IsAllowed()
  {
    var id = await CreateAppliedAsync();
    var start = Now.AddYears(5);

    var item = await Service.AddEventAsync(id, MeetingEvent(new MeetingInput(start.AddHours(1)), at: start));

    Assert.Equal(start, item.OccurredAt);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(-30)]
  public async Task AddEventAsync_MeetingEndNotAfterStart_FailsWithEndError(int minutesAfterStart)
  {
    var id = await CreateAppliedAsync();
    var start = Now.AddDays(1);

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
      Service.AddEventAsync(id, MeetingEvent(new MeetingInput(start.AddMinutes(minutesAfterStart)), at: start)));

    Assert.Contains("Meeting.EndUtc", ex.Errors.Keys);
    Assert.DoesNotContain(
      (await Service.FindAsync(id))!.Timeline,
      t => t.Type == ApplicationEventType.Screening);
  }

  [Theory]
  [InlineData(DateTimeKind.Local)]
  [InlineData(DateTimeKind.Unspecified)]
  public async Task AddEventAsync_MeetingEndNotUtc_FailsWithEndError(DateTimeKind kind)
  {
    var id = await CreateAppliedAsync();
    var end = DateTime.SpecifyKind(Now.AddDays(1).AddHours(1), kind);

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
      Service.AddEventAsync(id, MeetingEvent(new MeetingInput(end))));

    Assert.Contains("Meeting.EndUtc", ex.Errors.Keys);
  }

  [Fact]
  public async Task AddEventAsync_MeetingUnknownTimeZone_FailsWithTimeZoneError()
  {
    var id = await CreateAppliedAsync();

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
      Service.AddEventAsync(id, MeetingEvent(new MeetingInput(Now.AddDays(1).AddHours(1), "Mars/Base"))));

    Assert.Contains("Meeting.TimeZoneId", ex.Errors.Keys);
  }

  [Theory]
  [InlineData("not a url")]
  [InlineData("ftp://example.com/room")]
  [InlineData("/relative")]
  public async Task AddEventAsync_MeetingInvalidCallUrl_FailsWithCallUrlError(string url)
  {
    var id = await CreateAppliedAsync();

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
      Service.AddEventAsync(id, MeetingEvent(new MeetingInput(Now.AddDays(1).AddHours(1), CallUrl: url))));

    Assert.Contains("Meeting.CallUrl", ex.Errors.Keys);
  }

  [Theory]
  [InlineData("not a url")]
  [InlineData("javascript:alert(1)")]
  public async Task AddEventAsync_MeetingInvalidCalendarEventUrl_FailsWithCalendarEventUrlError(string url)
  {
    var id = await CreateAppliedAsync();

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
      Service.AddEventAsync(id, MeetingEvent(new MeetingInput(Now.AddDays(1).AddHours(1), CalendarEventUrl: url))));

    Assert.Contains("Meeting.CalendarEventUrl", ex.Errors.Keys);
  }

  [Fact]
  public async Task AddEventAsync_MeetingOnNote_FailsWithTypeError()
  {
    var id = await CreateAppliedAsync();

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
      Service.AddEventAsync(id, MeetingEvent(new MeetingInput(Now.AddDays(1).AddHours(1)), ApplicationEventType.Note)));

    Assert.Contains("Type", ex.Errors.Keys);
  }

  [Theory]
  [InlineData(ApplicationEventType.StageChanged)]
  [InlineData(ApplicationEventType.Offer)]
  [InlineData(ApplicationEventType.Rejected)]
  public async Task AddEventAsync_MeetingOnReservedType_FailsWithTypeError(ApplicationEventType type)
  {
    var id = await CreateAppliedAsync();

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
      Service.AddEventAsync(id, MeetingEvent(new MeetingInput(Now.AddDays(1).AddHours(1)), type)));

    Assert.Contains("Type", ex.Errors.Keys);
  }

  [Fact]
  public async Task AddEventAsync_MeetingWithoutApplication_FailsWithTypeError()
  {
    var created = await Service.CreateAsync(Input());

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
      Service.AddEventAsync(created.Id, MeetingEvent(new MeetingInput(Now.AddDays(1).AddHours(1)))));

    Assert.Contains("Type", ex.Errors.Keys);
    Assert.Empty((await Service.FindAsync(created.Id))!.Timeline);
  }
}
