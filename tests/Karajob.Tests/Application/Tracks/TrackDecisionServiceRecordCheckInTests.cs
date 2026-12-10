using Karajob.Application.Common;
using Karajob.Application.Tracks;
using Karajob.Domain.Tracks;
using Karajob.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Tracks;

public class TrackDecisionServiceRecordCheckInTests : TrackDecisionServiceFixture
{
  private static CheckInRecordInput Record(DateOnly? day = null, int motivation = 3, int confidence = 3, string? note = null)
  {
    return new CheckInRecordInput(day, motivation, confidence, note);
  }

  [Fact]
  public async Task RecordCheckInAsync_NoCheckInForWeek_CreatesAndReportsNotUpdated()
  {
    var trackId = await CreateActiveAsync();

    var result = await Decisions.RecordCheckInAsync(trackId, Record(CurrentWeek, 2, 3, "tired"));

    Assert.False(result.UpdatedExisting);
    Assert.NotEqual(Guid.Empty, result.CheckIn.Id);
    Assert.Equal(CurrentWeek, result.CheckIn.Week);
    Assert.Equal(2, result.CheckIn.Motivation);
    Assert.Equal(3, result.CheckIn.Confidence);
    Assert.Equal("tired", result.CheckIn.Note);
    Assert.Equal(25, result.CheckIn.AverageTenths);
    var stored = Assert.Single(await Decisions.ListCheckInsAsync(trackId));
    Assert.Equal(result.CheckIn, stored);
  }

  [Fact]
  public async Task RecordCheckInAsync_NullDay_UsesCurrentWeek()
  {
    var trackId = await CreateActiveAsync();

    var result = await Decisions.RecordCheckInAsync(trackId, Record());

    Assert.Equal(CurrentWeek, result.CheckIn.Week);
  }

  [Theory]
  [InlineData("Pacific/Auckland", 15, 23, 16)]
  [InlineData("America/Los_Angeles", 16, 2, 9)]
  public async Task RecordCheckInAsync_NullDayWithLocalDateInAnotherWeekThanUtc_UsesProfileZoneWeek(
    string timeZoneId,
    int utcDay,
    int utcHour,
    int expectedMonday)
  {
    var trackId = await CreateActiveAsync();
    Clock.UtcNow = Utc(11, utcDay, utcHour);
    var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);

    var result = await DecisionsFor(SeedData.OwnerId, zone).RecordCheckInAsync(trackId, Record());

    Assert.Equal(new DateOnly(2026, 11, expectedMonday), result.CheckIn.Week);
  }

  [Theory]
  [InlineData(2)]
  [InlineData(5)]
  [InlineData(8)]
  public async Task RecordCheckInAsync_ExplicitDay_NormalizesToThatWeeksMonday(int day)
  {
    var trackId = await CreateActiveAsync();

    var result = await Decisions.RecordCheckInAsync(trackId, Record(new DateOnly(2026, 11, day)));

    Assert.Equal(PreviousWeek, result.CheckIn.Week);
  }

  [Fact]
  public async Task RecordCheckInAsync_ExistingWeek_UpdatesScoresWithoutSecondRow()
  {
    var trackId = await CreateActiveAsync();
    var first = await Decisions.RecordCheckInAsync(trackId, Record(new DateOnly(2026, 11, 10), 2, 2));

    var second = await Decisions.RecordCheckInAsync(trackId, Record(new DateOnly(2026, 11, 12), 5, 4));

    Assert.True(second.UpdatedExisting);
    Assert.Equal(first.CheckIn.Id, second.CheckIn.Id);
    Assert.Equal(5, second.CheckIn.Motivation);
    Assert.Equal(4, second.CheckIn.Confidence);
    Assert.Equal(45, second.CheckIn.AverageTenths);
    Assert.Equal(1, await CountCheckInsAsync(trackId));
    Assert.Equal(second.CheckIn, Assert.Single(await Decisions.ListCheckInsAsync(trackId)));
  }

  [Fact]
  public async Task RecordCheckInAsync_CheckInSavedFromUi_IsReportedAsUpdated()
  {
    var trackId = await CreateActiveAsync();
    await Decisions.SaveCheckInAsync(trackId, CheckIn(CurrentWeek));

    var result = await Decisions.RecordCheckInAsync(trackId, Record(motivation: 4));

    Assert.True(result.UpdatedExisting);
    Assert.Equal(1, await CountCheckInsAsync(trackId));
  }

  [Fact]
  public async Task RecordCheckInAsync_CheckInOnlyInAnotherWeek_CreatesNewRow()
  {
    var trackId = await CreateActiveAsync();
    await Decisions.RecordCheckInAsync(trackId, Record(PreviousWeek));

    var result = await Decisions.RecordCheckInAsync(trackId, Record(CurrentWeek));

    Assert.False(result.UpdatedExisting);
    Assert.Equal(2, await CountCheckInsAsync(trackId));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task RecordCheckInAsync_UpdateWithBlankNote_KeepsStoredNote(string? note)
  {
    var trackId = await CreateActiveAsync();
    await Decisions.RecordCheckInAsync(trackId, Record(CurrentWeek, 2, 2, "keep me"));

    var result = await Decisions.RecordCheckInAsync(trackId, Record(CurrentWeek, 4, 4, note));

    Assert.Equal("keep me", result.CheckIn.Note);
    Assert.Equal(4, result.CheckIn.Motivation);
    Assert.Equal("keep me", Assert.Single(await Decisions.ListCheckInsAsync(trackId)).Note);
  }

  [Fact]
  public async Task RecordCheckInAsync_UpdateWithNewNote_ReplacesStoredNote()
  {
    var trackId = await CreateActiveAsync();
    await Decisions.RecordCheckInAsync(trackId, Record(CurrentWeek, note: "old"));

    var result = await Decisions.RecordCheckInAsync(trackId, Record(CurrentWeek, note: "new"));

    Assert.Equal("new", result.CheckIn.Note);
    Assert.Equal("new", Assert.Single(await Decisions.ListCheckInsAsync(trackId)).Note);
  }

  [Fact]
  public async Task RecordCheckInAsync_CreateWithBlankNote_StoresNull()
  {
    var trackId = await CreateActiveAsync();

    var result = await Decisions.RecordCheckInAsync(trackId, Record(note: "   "));

    Assert.Null(result.CheckIn.Note);
  }

  [Fact]
  public async Task SaveCheckInAsync_BlankNoteOverExistingNote_StillClearsIt()
  {
    var trackId = await CreateActiveAsync();
    await Decisions.SaveCheckInAsync(trackId, CheckIn(CurrentWeek, note: "old"));

    var details = await Decisions.SaveCheckInAsync(trackId, CheckIn(CurrentWeek, note: "  "));

    Assert.Null(details.Note);
  }

  [Theory]
  [InlineData(0, 3, nameof(CheckInRecordInput.Motivation))]
  [InlineData(6, 3, nameof(CheckInRecordInput.Motivation))]
  [InlineData(3, 0, nameof(CheckInRecordInput.Confidence))]
  [InlineData(3, 6, nameof(CheckInRecordInput.Confidence))]
  public async Task RecordCheckInAsync_ScoreOutOfRange_FailsOnThatFieldAndSavesNothing(int motivation, int confidence, string field)
  {
    var trackId = await CreateActiveAsync();

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Decisions.RecordCheckInAsync(trackId, Record(CurrentWeek, motivation, confidence)));

    Assert.Equal(field, Assert.Single(exception.Errors.Keys));
    Assert.Equal(0, await CountCheckInsAsync(trackId));
  }

  [Fact]
  public async Task RecordCheckInAsync_InvalidScoreForExistingWeek_KeepsStoredCheckIn()
  {
    var trackId = await CreateActiveAsync();
    await Decisions.RecordCheckInAsync(trackId, Record(CurrentWeek, 2, 2, "stored"));

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Decisions.RecordCheckInAsync(trackId, Record(CurrentWeek, 6, 5, "rejected")));

    var stored = Assert.Single(await Decisions.ListCheckInsAsync(trackId));
    Assert.Equal(2, stored.Motivation);
    Assert.Equal(2, stored.Confidence);
    Assert.Equal("stored", stored.Note);
  }

  [Fact]
  public async Task RecordCheckInAsync_FutureWeek_FailsOnDayAndSavesNothing()
  {
    var trackId = await CreateActiveAsync();

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Decisions.RecordCheckInAsync(trackId, Record(CurrentWeek.AddDays(7))));

    Assert.Contains(nameof(CheckInRecordInput.Day), exception.Errors.Keys);
    Assert.Equal(0, await CountCheckInsAsync(trackId));
  }

  [Theory]
  [InlineData(TrackStatus.Active)]
  [InlineData(TrackStatus.Expanded)]
  public async Task RecordCheckInAsync_ActiveOrExpanded_IsAccepted(TrackStatus status)
  {
    var trackId = await CreateActiveAsync(status: status);

    var result = await Decisions.RecordCheckInAsync(trackId, Record());

    Assert.Equal(CurrentWeek, result.CheckIn.Week);
  }

  [Theory]
  [InlineData(TrackStatus.Draft)]
  [InlineData(TrackStatus.Paused)]
  [InlineData(TrackStatus.Disabled)]
  public async Task RecordCheckInAsync_StatusNotAllowed_FailsWithEmptyKeyAndSavesNothing(TrackStatus status)
  {
    var trackId = await CreateActiveAsync(status: status);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Decisions.RecordCheckInAsync(trackId, Record()));

    Assert.Contains(string.Empty, exception.Errors.Keys);
    Assert.Equal(0, await CountCheckInsAsync(trackId));
  }

  [Fact]
  public async Task RecordCheckInAsync_UnknownTrack_ThrowsKeyNotFound()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() => Decisions.RecordCheckInAsync(Guid.NewGuid(), Record()));
  }

  [Fact]
  public async Task RecordCheckInAsync_TrackOfAnotherProfile_ThrowsKeyNotFoundAndSavesNothing()
  {
    var other = await CreateProfileAsync();
    var foreign = await CreateActiveAsync("Foreign", other);

    await Assert.ThrowsAsync<KeyNotFoundException>(() => Decisions.RecordCheckInAsync(foreign, Record()));

    Assert.Empty(await DecisionsFor(other).ListCheckInsAsync(foreign));
  }
}
