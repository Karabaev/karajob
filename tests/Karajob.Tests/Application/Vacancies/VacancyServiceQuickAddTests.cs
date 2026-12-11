using Karajob.Application.Common;
using Karajob.Application.Companies;
using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Domain.Vacancies;
using Karajob.Tests.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Vacancies;

public class VacancyServiceQuickAddTests : VacancyServiceFixture
{
  [Fact]
  public async Task QuickAddAsync_NewUrl_CreatesInboxVacancyWithManualSource()
  {
    var result = await Service.QuickAddAsync(new QuickAddInput("https://example.com/jobs/42", null));

    Assert.False(result.AlreadyExisted);
    Assert.Equal(VacancyStage.Inbox, result.Stage);
    var stored = await LoadAsync(result.VacancyId);
    Assert.Equal("https://example.com/jobs/42", stored.Url);
    Assert.Equal(VacancyStage.Inbox, stored.Stage);
    Assert.Equal(VacancySource.Manual, stored.Source);
    Assert.Null(stored.CompanyId);
    Assert.Null(stored.RoleId);
    Assert.Equal(Now, stored.DiscoveredAt);
    Assert.Empty(stored.Matches);
  }

  [Fact]
  public async Task QuickAddAsync_UrlWithTrackingAndWww_StoresNormalizedUrl()
  {
    var result = await Service.QuickAddAsync(new QuickAddInput("  http://www.Example.com/jobs/42/?utm_source=x  ", null));

    var stored = await LoadAsync(result.VacancyId);
    Assert.Equal("https://example.com/jobs/42", stored.Url);
  }

  [Fact]
  public async Task QuickAddAsync_NoteWithWhitespace_StoresTrimmedNote()
  {
    var result = await Service.QuickAddAsync(new QuickAddInput(DefaultUrl, "  call back  "));

    var stored = await LoadAsync(result.VacancyId);
    Assert.Equal("call back", stored.Notes);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task QuickAddAsync_BlankNote_StoresNullNotes(string? note)
  {
    var result = await Service.QuickAddAsync(new QuickAddInput(DefaultUrl, note));

    var stored = await LoadAsync(result.VacancyId);
    Assert.Null(stored.Notes);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("not a url")]
  [InlineData("ftp://example.com/jobs/1")]
  public async Task QuickAddAsync_InvalidUrl_FailsWithUrlErrorAndCreatesNothing(string url)
  {
    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.QuickAddAsync(new QuickAddInput(url, null)));

    Assert.Contains("Url", ex.Errors.Keys);
    Assert.Equal(0, await CountVacanciesAsync());
  }

  [Fact]
  public async Task QuickAddAsync_DuplicateUrlAfterNormalization_ReturnsExistingWithoutChanges()
  {
    var first = await Service.QuickAddAsync(new QuickAddInput("https://example.com/jobs/1", "original"));

    var second = await Service.QuickAddAsync(new QuickAddInput("http://www.EXAMPLE.com/jobs/1/?utm_source=x", "other"));

    Assert.True(second.AlreadyExisted);
    Assert.Equal(first.VacancyId, second.VacancyId);
    Assert.Equal(VacancyStage.Inbox, second.Stage);
    Assert.Equal(1, await CountVacanciesAsync());
    var stored = await LoadAsync(first.VacancyId);
    Assert.Equal("original", stored.Notes);
  }

  [Fact]
  public async Task QuickAddAsync_DuplicateOfTargetedVacancy_ReturnsItsStage()
  {
    var trackId = await CreateTrackAsync();
    var created = await Service.CreateAsync(Input(trackIds: [trackId]));
    await MutateAsync(created.Id, v => v.MoveTo(VacancyStage.Targeted, Now.AddHours(1)));

    var result = await Service.QuickAddAsync(new QuickAddInput(DefaultUrl, null));

    Assert.True(result.AlreadyExisted);
    Assert.Equal(created.Id, result.VacancyId);
    Assert.Equal(VacancyStage.Targeted, result.Stage);
    Assert.Equal(1, await CountVacanciesAsync());
  }

  [Fact]
  public async Task QuickAddAsync_SameUrlOwnedByAnotherUser_CreatesNewVacancy()
  {
    var user = await PersistenceFixtures.AddUserAsync(Database);
    await ServiceFor(user.Id).QuickAddAsync(new QuickAddInput(DefaultUrl, null));

    var result = await Service.QuickAddAsync(new QuickAddInput(DefaultUrl, null));

    Assert.False(result.AlreadyExisted);
  }

  [Fact]
  public async Task CountAsync_CountsOnlyRequestedStage()
  {
    var trackId = await CreateTrackAsync();
    await Service.QuickAddAsync(new QuickAddInput("https://example.com/jobs/1", null));
    await Service.QuickAddAsync(new QuickAddInput("https://example.com/jobs/2", null));
    var targeted = await Service.CreateAsync(Input("https://example.com/jobs/3", trackIds: [trackId]));
    await MutateAsync(targeted.Id, v => v.MoveTo(VacancyStage.Targeted, Now.AddHours(1)));

    Assert.Equal(2, await Service.CountAsync(VacancyStage.Inbox));
    Assert.Equal(1, await Service.CountAsync(VacancyStage.Targeted));
    Assert.Equal(0, await Service.CountAsync(VacancyStage.Applied));
  }

  [Fact]
  public async Task CountAsync_IgnoresOtherUsersVacancies()
  {
    var user = await PersistenceFixtures.AddUserAsync(Database);
    await ServiceFor(user.Id).QuickAddAsync(new QuickAddInput(DefaultUrl, null));

    Assert.Equal(0, await Service.CountAsync(VacancyStage.Inbox));
  }

  [Fact]
  public async Task FindByUrlAsync_ExistingVacancy_ReturnsItsSummary()
  {
    var company = await Companies.CreateAsync(
      new CompanyInput("pixel-forge", "Pixel Forge", "https://pixel-forge.example", null, [], [], []));
    var created = await Service.CreateAsync(Input(companyId: company.Id, title: "Senior Unity Dev"));

    var found = await Service.FindByUrlAsync(DefaultUrl);

    Assert.Equal(
      new ExistingVacancy(
        created.Id,
        DefaultUrl,
        "Senior Unity Dev",
        "Pixel Forge",
        VacancyStage.Inbox,
        "https://pixel-forge.example/favicon.ico"),
      found);
  }

  [Fact]
  public async Task FindByUrlAsync_VacancyWithoutTitleAndCompany_ReturnsNullsForThem()
  {
    var added = await Service.QuickAddAsync(new QuickAddInput(DefaultUrl, null));

    var found = await Service.FindByUrlAsync(DefaultUrl);

    Assert.Equal(new ExistingVacancy(added.VacancyId, DefaultUrl, null, null, VacancyStage.Inbox, null), found);
  }

  [Fact]
  public async Task FindByUrlAsync_UrlDiffersOnlyBeforeNormalization_FindsVacancy()
  {
    var added = await Service.QuickAddAsync(new QuickAddInput(DefaultUrl, null));

    var found = await Service.FindByUrlAsync("  http://www.EXAMPLE.com/jobs/1/?utm_source=x  ");

    Assert.Equal(added.VacancyId, found?.Id);
  }

  [Theory]
  [InlineData(VacancyStage.Targeted)]
  [InlineData(VacancyStage.Applied)]
  [InlineData(VacancyStage.Closed)]
  [InlineData(VacancyStage.Dismissed)]
  public async Task FindByUrlAsync_VacancyAtStage_ReturnsThatStage(VacancyStage stage)
  {
    var id = await CreateAtStageAsync(stage);

    var found = await Service.FindByUrlAsync(DefaultUrl);

    Assert.Equal(id, found?.Id);
    Assert.Equal(stage, found?.Stage);
  }

  [Fact]
  public async Task FindByUrlAsync_UnknownUrl_ReturnsNull()
  {
    await Service.QuickAddAsync(new QuickAddInput(DefaultUrl, null));

    var found = await Service.FindByUrlAsync("https://example.com/jobs/2");

    Assert.Null(found);
  }

  [Fact]
  public async Task FindByUrlAsync_AnotherUsersVacancy_ReturnsNull()
  {
    var user = await PersistenceFixtures.AddUserAsync(Database);
    await ServiceFor(user.Id).QuickAddAsync(new QuickAddInput(DefaultUrl, null));

    var found = await Service.FindByUrlAsync(DefaultUrl);

    Assert.Null(found);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("not a url")]
  [InlineData("ftp://example.com/jobs/1")]
  public async Task FindByUrlAsync_InvalidUrl_ThrowsValidationFailed(string url)
  {
    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.FindByUrlAsync(url));
  }

  [Fact]
  public async Task ReturnToInboxAsync_DismissedVacancy_MovesToInboxAndClearsDismissReason()
  {
    var id = await CreateAtStageAsync(VacancyStage.Dismissed);

    await Service.ReturnToInboxAsync(id, null);

    var stored = await LoadAsync(id);
    Assert.Equal(VacancyStage.Inbox, stored.Stage);
    Assert.Null(stored.DismissReason);
  }

  [Fact]
  public async Task ReturnToInboxAsync_DismissedVacancy_AddsStageChangedEventWithClockTime()
  {
    var id = await CreateAtStageAsync(VacancyStage.Dismissed);
    Clock.UtcNow = Now.AddDays(2);

    await Service.ReturnToInboxAsync(id, null);

    var added = Assert.Single((await LoadAsync(id)).Events, e => e.ToStage == VacancyStage.Inbox);
    Assert.Equal(ApplicationEventType.StageChanged, added.Type);
    Assert.Equal(VacancyStage.Dismissed, added.FromStage);
    Assert.Equal(Now.AddDays(2), added.OccurredAt);
  }

  [Fact]
  public async Task ReturnToInboxAsync_WithNote_AddsTrimmedNoteEventWithClockTime()
  {
    var id = await CreateAtStageAsync(VacancyStage.Dismissed);
    Clock.UtcNow = Now.AddDays(2);

    await Service.ReturnToInboxAsync(id, "  worth another look  ");

    var note = Assert.Single((await LoadAsync(id)).Events, e => e.Type == ApplicationEventType.Note);
    Assert.Equal("worth another look", note.Note);
    Assert.Equal(Now.AddDays(2), note.OccurredAt);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task ReturnToInboxAsync_BlankNote_AddsNoNoteEvent(string? note)
  {
    var id = await CreateAtStageAsync(VacancyStage.Dismissed);

    await Service.ReturnToInboxAsync(id, note);

    var stored = await LoadAsync(id);
    Assert.Equal(VacancyStage.Inbox, stored.Stage);
    Assert.DoesNotContain(stored.Events, e => e.Type == ApplicationEventType.Note);
  }

  [Theory]
  [InlineData(VacancyStage.Inbox)]
  [InlineData(VacancyStage.Targeted)]
  [InlineData(VacancyStage.Preparing)]
  [InlineData(VacancyStage.Applied)]
  [InlineData(VacancyStage.Interviewing)]
  [InlineData(VacancyStage.Closed)]
  public async Task ReturnToInboxAsync_VacancyNotDismissed_ThrowsValidationFailedAndWritesNothing(VacancyStage stage)
  {
    var id = await CreateAtStageAsync(stage);
    var eventCount = (await LoadAsync(id)).Events.Count;

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.ReturnToInboxAsync(id, "note"));

    var stored = await LoadAsync(id);
    Assert.Equal(stage, stored.Stage);
    Assert.Equal(eventCount, stored.Events.Count);
  }

  [Fact]
  public async Task ReturnToInboxAsync_AnotherUsersVacancy_ThrowsKeyNotFound()
  {
    var id = await CreateAtStageAsync(VacancyStage.Dismissed);
    var other = await PersistenceFixtures.AddUserAsync(Database);

    await Assert.ThrowsAsync<KeyNotFoundException>(() => ServiceFor(other.Id).ReturnToInboxAsync(id, null));

    Assert.Equal(VacancyStage.Dismissed, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task ReopenAsync_WithNote_ReopensAndAddsTrimmedNoteEventWithClockTime()
  {
    var id = await CreateAtStageAsync(VacancyStage.Closed);
    Clock.UtcNow = Now.AddDays(2);

    await Service.ReopenAsync(id, VacancyStage.Closed, VacancyStage.Applied, "  they wrote back  ");

    var stored = await LoadAsync(id);
    Assert.Equal(VacancyStage.Applied, stored.Stage);
    var note = Assert.Single(stored.Events, e => e.Type == ApplicationEventType.Note);
    Assert.Equal("they wrote back", note.Note);
    Assert.Equal(Now.AddDays(2), note.OccurredAt);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task ReopenAsync_BlankNote_AddsNoNoteEvent(string? note)
  {
    var id = await CreateAtStageAsync(VacancyStage.Closed);

    await Service.ReopenAsync(id, VacancyStage.Closed, VacancyStage.Applied, note);

    var stored = await LoadAsync(id);
    Assert.Equal(VacancyStage.Applied, stored.Stage);
    Assert.DoesNotContain(stored.Events, e => e.Type == ApplicationEventType.Note);
  }

  [Fact]
  public async Task ReopenAsync_WithNoteAndStaleExpectedStage_WritesNothing()
  {
    var id = await CreateAtStageAsync(VacancyStage.Applied);
    var eventCount = (await LoadAsync(id)).Events.Count;

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.ReopenAsync(id, VacancyStage.Closed, VacancyStage.Applied, "note"));

    Assert.Equal(eventCount, (await LoadAsync(id)).Events.Count);
  }

  [Theory]
  [InlineData(VacancyStage.Inbox)]
  [InlineData(VacancyStage.Targeted)]
  [InlineData(VacancyStage.Preparing)]
  [InlineData(VacancyStage.Applied)]
  [InlineData(VacancyStage.Interviewing)]
  public async Task AddNoteAsync_Note_AddsTrimmedNoteEventAndKeepsStage(VacancyStage stage)
  {
    var id = await CreateAtStageAsync(stage);
    Clock.UtcNow = Now.AddDays(2);

    await Service.AddNoteAsync(id, "  recruiter pinged  ");

    var stored = await LoadAsync(id);
    Assert.Equal(stage, stored.Stage);
    var note = Assert.Single(stored.Events, e => e.Type == ApplicationEventType.Note);
    Assert.Equal("recruiter pinged", note.Note);
    Assert.Equal(Now.AddDays(2), note.OccurredAt);
  }

  [Fact]
  public async Task AddNoteAsync_VacancyWithNotes_LeavesNotesFieldUntouched()
  {
    var added = await Service.QuickAddAsync(new QuickAddInput(DefaultUrl, "original"));

    await Service.AddNoteAsync(added.VacancyId, "later");

    Assert.Equal("original", (await LoadAsync(added.VacancyId)).Notes);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public async Task AddNoteAsync_BlankNote_ThrowsValidationFailedAndWritesNothing(string note)
  {
    var id = await CreateAtStageAsync(VacancyStage.Inbox);
    var eventCount = (await LoadAsync(id)).Events.Count;

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.AddNoteAsync(id, note));

    Assert.Equal(eventCount, (await LoadAsync(id)).Events.Count);
  }

  [Fact]
  public async Task AddNoteAsync_AnotherUsersVacancy_ThrowsKeyNotFound()
  {
    var id = await CreateAtStageAsync(VacancyStage.Inbox);
    var other = await PersistenceFixtures.AddUserAsync(Database);

    await Assert.ThrowsAsync<KeyNotFoundException>(() => ServiceFor(other.Id).AddNoteAsync(id, "note"));

    Assert.DoesNotContain((await LoadAsync(id)).Events, e => e.Type == ApplicationEventType.Note);
  }

  private async Task<Guid> CreateAtStageAsync(VacancyStage stage)
  {
    if (stage == VacancyStage.Inbox)
    {
      return (await Service.CreateAsync(Input())).Id;
    }

    if (stage == VacancyStage.Dismissed)
    {
      var vacancy = await Service.CreateAsync(Input());
      await Service.DismissAsync(vacancy.Id, new DismissInput(DismissReason.WrongStack, null));
      return vacancy.Id;
    }

    var trackId = await CreateTrackAsync();
    return await CreateOnBoardAsync(stage, trackId);
  }
}
