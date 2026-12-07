using Karajob.Application.Common;
using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.Vacancies;

public class VacancyServiceBoardTests : VacancyServiceFixture
{
  [Fact]
  public async Task GetBoardAsync_MixedStages_ReturnsOnlyBoardStages()
  {
    var trackId = await CreateTrackAsync();
    foreach (var (stage, i) in BoardMoves.Columns.Select((s, i) => (s, i)))
    {
      await CreateOnBoardAsync(stage, trackId, $"https://example.com/jobs/board-{i}");
    }

    await CreateOnBoardAsync(VacancyStage.Inbox, trackId, "https://example.com/jobs/inbox");
    var dismissed = await CreateOnBoardAsync(VacancyStage.Targeted, trackId, "https://example.com/jobs/dismissed");
    await Service.DismissAsync(dismissed, new DismissInput(DismissReason.Other, null));

    var board = await Service.GetBoardAsync(null);

    Assert.Equal(BoardMoves.Columns.OrderBy(s => s), board.Cards.Select(c => c.Stage).OrderBy(s => s));
  }

  [Fact]
  public async Task GetBoardAsync_Cards_AreOrderedByDiscoveredAtDescending()
  {
    var trackId = await CreateTrackAsync();
    Clock.UtcNow = Now;
    var older = await CreateOnBoardAsync(VacancyStage.Targeted, trackId, "https://example.com/jobs/older");
    Clock.UtcNow = Now.AddDays(2);
    var newer = await CreateOnBoardAsync(VacancyStage.Targeted, trackId, "https://example.com/jobs/newer");
    Clock.UtcNow = Now.AddDays(1);
    var middle = await CreateOnBoardAsync(VacancyStage.Targeted, trackId, "https://example.com/jobs/middle");

    var board = await Service.GetBoardAsync(null);

    Assert.Equal([newer, middle, older], board.Cards.Select(c => c.Id));
  }

  [Fact]
  public async Task GetBoardAsync_VacancyWithCompanyAndRole_ResolvesNames()
  {
    var trackId = await CreateTrackAsync();
    var companyId = await CreateCompanyAsync("pixel-forge");
    var vacancy = await Service.CreateAsync(Input(
      companyId: companyId,
      roleId: SeedData.UnityDeveloperRoleId,
      trackIds: [trackId]));
    await Service.MoveToBoardAsync(vacancy.Id, [trackId]);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.Equal("pixel-forge", card.CompanyName);
    Assert.False(string.IsNullOrWhiteSpace(card.RoleName));
    Assert.Equal(DefaultUrl, card.Url);
  }

  [Fact]
  public async Task GetBoardAsync_VacancyWithoutCompanyAndRole_HasNullNames()
  {
    var trackId = await CreateTrackAsync();
    await CreateOnBoardAsync(VacancyStage.Targeted, trackId);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.Null(card.CompanyName);
    Assert.Null(card.RoleName);
    Assert.Null(card.Outcome);
  }

  [Fact]
  public async Task GetBoardAsync_ClosedVacancy_CardCarriesOutcome()
  {
    var trackId = await CreateTrackAsync();
    await CreateOnBoardAsync(VacancyStage.Closed, trackId, outcome: ApplicationOutcome.Offer);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.Equal(VacancyStage.Closed, card.Stage);
    Assert.Equal(ApplicationOutcome.Offer, card.Outcome);
  }

  [Fact]
  public async Task GetBoardAsync_ClosedVacancies_CountsOutcomesIncludingZeros()
  {
    var trackId = await CreateTrackAsync();
    await CreateOnBoardAsync(VacancyStage.Closed, trackId, "https://example.com/jobs/1", ApplicationOutcome.Rejected);
    await CreateOnBoardAsync(VacancyStage.Closed, trackId, "https://example.com/jobs/2", ApplicationOutcome.Rejected);
    await CreateOnBoardAsync(VacancyStage.Closed, trackId, "https://example.com/jobs/3", ApplicationOutcome.Offer);

    var board = await Service.GetBoardAsync(null);

    Assert.Equal(4, board.ClosedOutcomes.Count);
    Assert.Equal(1, board.ClosedOutcomes[ApplicationOutcome.Offer]);
    Assert.Equal(2, board.ClosedOutcomes[ApplicationOutcome.Rejected]);
    Assert.Equal(0, board.ClosedOutcomes[ApplicationOutcome.Ghosted]);
    Assert.Equal(0, board.ClosedOutcomes[ApplicationOutcome.Withdrawn]);
  }

  [Fact]
  public async Task GetBoardAsync_EmptyBoard_ReturnsNoCardsAndZeroCounts()
  {
    var board = await Service.GetBoardAsync(null);

    Assert.Empty(board.Cards);
    Assert.Equal(4, board.ClosedOutcomes.Count);
    Assert.All(board.ClosedOutcomes.Values, count => Assert.Equal(0, count));
  }

  [Fact]
  public async Task GetBoardAsync_TrackFilter_ReturnsOnlyMatchedVacanciesAcrossStages()
  {
    var wanted = await CreateTrackAsync("Wanted");
    var other = await CreateTrackAsync("Other");
    var targeted = await CreateOnBoardAsync(VacancyStage.Targeted, wanted, "https://example.com/jobs/1");
    var closed = await CreateOnBoardAsync(VacancyStage.Closed, wanted, "https://example.com/jobs/2");
    await CreateOnBoardAsync(VacancyStage.Targeted, other, "https://example.com/jobs/3");

    var board = await Service.GetBoardAsync(wanted);

    Assert.Equal(new[] { closed, targeted }.Order(), board.Cards.Select(c => c.Id).Order());
  }

  [Fact]
  public async Task GetBoardAsync_TrackFilter_CountsOutcomesOnlyForFilteredClosedCards()
  {
    var wanted = await CreateTrackAsync("Wanted");
    var other = await CreateTrackAsync("Other");
    await CreateOnBoardAsync(VacancyStage.Closed, wanted, "https://example.com/jobs/1", ApplicationOutcome.Offer);
    await CreateOnBoardAsync(VacancyStage.Closed, other, "https://example.com/jobs/2", ApplicationOutcome.Offer);
    await CreateOnBoardAsync(VacancyStage.Closed, other, "https://example.com/jobs/3", ApplicationOutcome.Ghosted);

    var board = await Service.GetBoardAsync(wanted);

    Assert.Equal(1, board.ClosedOutcomes[ApplicationOutcome.Offer]);
    Assert.Equal(0, board.ClosedOutcomes[ApplicationOutcome.Ghosted]);
  }

  [Fact]
  public async Task GetBoardAsync_OtherUsersVacancies_AreNotVisible()
  {
    var otherUserId = (await PersistenceFixtures.AddUserAsync(Database)).Id;
    var otherTrack = await CreateTrackAsync("Theirs", otherUserId);
    var otherService = ServiceFor(otherUserId);
    var theirs = await otherService.CreateAsync(Input("https://example.com/jobs/theirs", trackIds: [otherTrack]));
    await otherService.MoveToBoardAsync(theirs.Id, [otherTrack]);
    var trackId = await CreateTrackAsync();
    var mine = await CreateOnBoardAsync(VacancyStage.Targeted, trackId, "https://example.com/jobs/mine");

    var board = await Service.GetBoardAsync(null);

    Assert.Equal(mine, Assert.Single(board.Cards).Id);
  }

  [Fact]
  public async Task GetBoardAsync_VacancyWithSingleStageChange_StageEnteredAtIsThatEvent()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Targeted, trackId);
    Clock.UtcNow = Now.AddDays(2);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.Equal(id, card.Id);
    Assert.Equal(LastStageChange(await LoadAsync(id)), card.StageEnteredAt);
  }

  [Fact]
  public async Task GetBoardAsync_MovedToPreparingLater_StageEnteredAtIsLatestStageChange()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Targeted, trackId);
    Clock.UtcNow = Now.AddDays(3);
    await Service.MoveAsync(id, VacancyStage.Targeted, VacancyStage.Preparing);
    Clock.UtcNow = Now.AddDays(5);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.Equal(Now.AddDays(3), card.StageEnteredAt);
    Assert.Equal(2, card.StageDays);
  }

  [Fact]
  public async Task GetBoardAsync_BackDatedApplied_StageEnteredAtIsAppliedAt()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);
    Clock.UtcNow = Now.AddDays(10);
    var appliedAt = Now.AddDays(5);
    await Service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, cvVersionId, appliedAt));

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.Equal(appliedAt, card.StageEnteredAt);
    Assert.Equal(5, card.StageDays);
  }

  [Fact]
  public async Task GetBoardAsync_StageEnteredOnSameLocalDay_StageDaysIsZero()
  {
    var trackId = await CreateTrackAsync();
    await CreateOnBoardAsync(VacancyStage.Targeted, trackId);
    Clock.UtcNow = Now.AddHours(5);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.Equal(0, card.StageDays);
  }

  [Fact]
  public async Task GetBoardAsync_StageEnteredDaysAgo_StageDaysIsCalendarDifference()
  {
    var trackId = await CreateTrackAsync();
    await CreateOnBoardAsync(VacancyStage.Preparing, trackId);
    Clock.UtcNow = Now.AddHours(1).AddDays(3);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.Equal(3, card.StageDays);
  }

  [Fact]
  public async Task GetBoardAsync_MoscowUser_StageDaysCountsLocalCalendarDays()
  {
    var moscow = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");
    var trackId = await CreateTrackAsync();
    await CreateOnBoardAsync(VacancyStage.Targeted, trackId);
    Clock.UtcNow = new DateTime(2026, 11, 12, 21, 30, 0, DateTimeKind.Utc);

    var card = Assert.Single((await ServiceFor(SeedData.OwnerId, moscow).GetBoardAsync(null)).Cards);

    Assert.Equal(1, card.StageDays);
  }

  [Fact]
  public async Task GetBoardAsync_AppliedIdleForMaturationDays_IsStale()
  {
    var trackId = await CreateTrackAsync();
    await CreateOnBoardAsync(VacancyStage.Applied, trackId);
    Clock.UtcNow = Now.AddHours(1).AddDays(14);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.True(card.IsStale);
    Assert.Equal(14, card.StageDays);
  }

  [Fact]
  public async Task GetBoardAsync_SeveralApplied_EachCardGetsItsOwnAgeAndStaleness()
  {
    var trackId = await CreateTrackAsync();
    Clock.UtcNow = Now;
    var old = await CreateOnBoardAsync(VacancyStage.Applied, trackId, "https://example.com/jobs/old");
    Clock.UtcNow = Now.AddDays(10);
    var fresh = await CreateOnBoardAsync(VacancyStage.Applied, trackId, "https://example.com/jobs/fresh");
    Clock.UtcNow = Now.AddHours(1).AddDays(14);

    var cards = (await Service.GetBoardAsync(null)).Cards.ToDictionary(c => c.Id);

    Assert.Equal(Now.AddHours(1), cards[old].StageEnteredAt);
    Assert.Equal(14, cards[old].StageDays);
    Assert.True(cards[old].IsStale);
    Assert.Equal(Now.AddDays(10).AddHours(1), cards[fresh].StageEnteredAt);
    Assert.Equal(4, cards[fresh].StageDays);
    Assert.False(cards[fresh].IsStale);
  }

  [Fact]
  public async Task GetBoardAsync_AppliedIdleOneDayBelowMaturation_IsNotStale()
  {
    var trackId = await CreateTrackAsync();
    await CreateOnBoardAsync(VacancyStage.Applied, trackId);
    Clock.UtcNow = Now.AddHours(1).AddDays(13);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.False(card.IsStale);
  }

  [Fact]
  public async Task GetBoardAsync_AppliedWithRecentNote_IsNotStaleButKeepsStageDays()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Applied, trackId);
    await Service.AddEventAsync(id, new VacancyEventInput(ApplicationEventType.Note, Now.AddDays(20), "pinged"));
    Clock.UtcNow = Now.AddDays(30);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.False(card.IsStale);
    Assert.Equal(30, card.StageDays);
  }

  [Fact]
  public async Task GetBoardAsync_AppliedWithOldNote_IsStaleFromNoteDate()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Applied, trackId);
    await Service.AddEventAsync(id, new VacancyEventInput(ApplicationEventType.Note, Now.AddDays(20), "pinged"));
    Clock.UtcNow = Now.AddDays(34);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.True(card.IsStale);
  }

  [Fact]
  public async Task GetBoardAsync_ShortenedMaturationDays_StaleThresholdFollowsGoal()
  {
    var trackId = await CreateTrackAsync();
    await CreateOnBoardAsync(VacancyStage.Applied, trackId);
    Clock.UtcNow = Now.AddHours(1).AddDays(8);
    Assert.False(Assert.Single((await Service.GetBoardAsync(null)).Cards).IsStale);

    await SetMaturationDaysAsync(7);

    Assert.True(Assert.Single((await Service.GetBoardAsync(null)).Cards).IsStale);
  }

  [Fact]
  public async Task GetBoardAsync_ExtendedMaturationDays_StaleThresholdFollowsGoal()
  {
    var trackId = await CreateTrackAsync();
    await CreateOnBoardAsync(VacancyStage.Applied, trackId);
    Clock.UtcNow = Now.AddHours(1).AddDays(14);
    await SetMaturationDaysAsync(30);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.False(card.IsStale);
  }

  [Theory]
  [InlineData(VacancyStage.Targeted)]
  [InlineData(VacancyStage.Preparing)]
  [InlineData(VacancyStage.Interviewing)]
  [InlineData(VacancyStage.Closed)]
  public async Task GetBoardAsync_NonAppliedStageIdleForLong_IsNeverStale(VacancyStage stage)
  {
    var trackId = await CreateTrackAsync();
    await CreateOnBoardAsync(stage, trackId);
    Clock.UtcNow = Now.AddDays(60);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.False(card.IsStale);
    Assert.Equal(60, card.StageDays);
  }

  [Fact]
  public async Task MoveAsync_TargetedToPreparing_ChangesStageAndAddsStageEvent()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Targeted, trackId);
    Clock.UtcNow = Now.AddHours(5);

    await Service.MoveAsync(id, VacancyStage.Targeted, VacancyStage.Preparing);

    var vacancy = await LoadAsync(id);
    Assert.Equal(VacancyStage.Preparing, vacancy.Stage);
    var last = vacancy.Events.OrderBy(e => e.OccurredAt).Last();
    Assert.Equal(ApplicationEventType.StageChanged, last.Type);
    Assert.Equal(VacancyStage.Targeted, last.FromStage);
    Assert.Equal(VacancyStage.Preparing, last.ToStage);
  }

  [Fact]
  public async Task MoveAsync_PreparingBackToTargeted_ChangesStage()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    await Service.MoveAsync(id, VacancyStage.Preparing, VacancyStage.Targeted);

    Assert.Equal(VacancyStage.Targeted, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task MoveAsync_AppliedToInterviewing_ChangesStage()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Applied, trackId);

    await Service.MoveAsync(id, VacancyStage.Applied, VacancyStage.Interviewing);

    Assert.Equal(VacancyStage.Interviewing, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task MoveAsync_ClosedToApplied_ReopensAndClearsOutcome()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Closed, trackId, outcome: ApplicationOutcome.Rejected);

    await Service.MoveAsync(id, VacancyStage.Closed, VacancyStage.Applied);

    var vacancy = await LoadAsync(id);
    Assert.Equal(VacancyStage.Applied, vacancy.Stage);
    Assert.Null(vacancy.Application!.Outcome);
  }

  [Fact]
  public async Task MoveAsync_ClosedToInterviewing_ReopensAndClearsOutcome()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Closed, trackId, outcome: ApplicationOutcome.Ghosted);

    await Service.MoveAsync(id, VacancyStage.Closed, VacancyStage.Interviewing);

    var vacancy = await LoadAsync(id);
    Assert.Equal(VacancyStage.Interviewing, vacancy.Stage);
    Assert.Null(vacancy.Application!.Outcome);
  }

  [Fact]
  public async Task MoveAsync_StaleExpectedStage_ThrowsValidationAndKeepsStage()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.MoveAsync(id, VacancyStage.Targeted, VacancyStage.Preparing));

    Assert.Equal(VacancyStage.Preparing, (await LoadAsync(id)).Stage);
  }

  [Theory]
  [InlineData(VacancyStage.Targeted, VacancyStage.Applied)]
  [InlineData(VacancyStage.Preparing, VacancyStage.Applied)]
  [InlineData(VacancyStage.Applied, VacancyStage.Closed)]
  [InlineData(VacancyStage.Targeted, VacancyStage.Interviewing)]
  [InlineData(VacancyStage.Targeted, VacancyStage.Targeted)]
  [InlineData(VacancyStage.Targeted, VacancyStage.Dismissed)]
  public async Task MoveAsync_NonDirectMove_ThrowsValidationAndAddsNoEvent(VacancyStage from, VacancyStage to)
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(from, trackId);
    var eventsBefore = (await LoadAsync(id)).Events.Count;

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.MoveAsync(id, from, to));

    var vacancy = await LoadAsync(id);
    Assert.Equal(from, vacancy.Stage);
    Assert.Equal(eventsBefore, vacancy.Events.Count);
  }

  [Fact]
  public async Task MoveAsync_UnknownVacancy_ThrowsKeyNotFound()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(
      () => Service.MoveAsync(Guid.NewGuid(), VacancyStage.Targeted, VacancyStage.Preparing));
  }

  [Fact]
  public async Task GetApplyOptionsAsync_Vacancy_ListsOnlyMatchedTracks()
  {
    var matched = await CreateTrackAsync("Matched");
    await CreateTrackAsync("Unmatched");
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, matched);

    var options = await Service.GetApplyOptionsAsync(id);

    var option = Assert.Single(options.Tracks);
    Assert.Equal(matched, option.Id);
    Assert.Equal("Matched", option.Name);
  }

  [Fact]
  public async Task GetApplyOptionsAsync_TrackWithPrimaryCv_ListsCvNameAndVersionsNewestFirst()
  {
    var trackId = await CreateTrackAsync();
    var (documentId, oldest) = await CreateCvAsync("Primary", "v1.pdf");
    Clock.UtcNow = Now.AddDays(1);
    var middle = await AddCvVersionAsync(documentId, "v2.pdf");
    Clock.UtcNow = Now.AddDays(2);
    var newest = await AddCvVersionAsync(documentId, "v3.pdf");
    await MutateTrackAsync(trackId, h => h.PrimaryCvDocumentId = documentId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    var option = Assert.Single((await Service.GetApplyOptionsAsync(id)).Tracks);

    Assert.Equal("Primary", option.CvName);
    Assert.Equal([newest, middle, oldest], option.CvVersions.Select(v => v.Id));
    Assert.Equal([Now.AddDays(2), Now.AddDays(1), Now], option.CvVersions.Select(v => v.CreatedAt));
  }

  [Fact]
  public async Task GetApplyOptionsAsync_OtherCvs_VersionsAreNotListed()
  {
    var trackId = await CreateTrackAsync();
    var (primary, primaryVersion) = await CreateCvAsync("Primary", "primary.pdf");
    var (other, _) = await CreateCvAsync("Other", "other-1.pdf");
    await AddCvVersionAsync(other, "other-2.pdf");
    await MutateTrackAsync(trackId, h => h.PrimaryCvDocumentId = primary);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    var option = Assert.Single((await Service.GetApplyOptionsAsync(id)).Tracks);

    Assert.Equal(primaryVersion, Assert.Single(option.CvVersions).Id);
  }

  [Fact]
  public async Task GetApplyOptionsAsync_TrackWithoutPrimaryCv_HasNoCvData()
  {
    var trackId = await CreateTrackAsync();
    await CreateCvAsync("Unrelated", "cv.pdf", tags: ["unity"]);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    var option = Assert.Single((await Service.GetApplyOptionsAsync(id)).Tracks);

    Assert.Null(option.CvName);
    Assert.Empty(option.CvTags);
    Assert.Empty(option.CvVersions);
  }

  [Fact]
  public async Task GetApplyOptionsAsync_PrimaryCvWithTags_ReturnsTagsSortedByNameWithColors()
  {
    var trackId = await CreateTrackAsync();
    var (documentId, _) = await CreateCvAsync("Primary", "cv.pdf", tags: ["unity", "backend", "csharp"]);
    await SetTagColorAsync("csharp", "#112233");
    await SetTagColorAsync("unity", "#aabbcc");
    await MutateTrackAsync(trackId, h => h.PrimaryCvDocumentId = documentId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    var option = Assert.Single((await Service.GetApplyOptionsAsync(id)).Tracks);

    Assert.Equal(["backend", "csharp", "unity"], option.CvTags.Select(t => t.Name));
    Assert.Equal([null, "#112233", "#aabbcc"], option.CvTags.Select(t => t.Color));
  }

  [Fact]
  public async Task GetApplyOptionsAsync_PrimaryCvWithoutTags_ReturnsEmptyTags()
  {
    var trackId = await CreateTrackAsync();
    var (documentId, _) = await CreateCvAsync("Primary", "cv.pdf");
    await CreateCvAsync("Tagged", "tagged.pdf", tags: ["unity"]);
    await MutateTrackAsync(trackId, h => h.PrimaryCvDocumentId = documentId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    var option = Assert.Single((await Service.GetApplyOptionsAsync(id)).Tracks);

    Assert.Empty(option.CvTags);
  }

  [Fact]
  public async Task GetApplyOptionsAsync_OtherUsersCvAsPrimary_IsNotExposed()
  {
    var otherUserId = (await PersistenceFixtures.AddUserAsync(Database)).Id;
    var (theirs, _) = await CreateCvAsync("Theirs", "theirs.pdf", otherUserId, ["secret"]);
    var trackId = await CreateTrackAsync();
    await MutateTrackAsync(trackId, h => h.PrimaryCvDocumentId = theirs);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    var option = Assert.Single((await Service.GetApplyOptionsAsync(id)).Tracks);

    Assert.Null(option.CvName);
    Assert.Empty(option.CvTags);
    Assert.Empty(option.CvVersions);
  }

  [Fact]
  public async Task GetApplyOptionsAsync_UnknownVacancy_ThrowsKeyNotFound()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.GetApplyOptionsAsync(Guid.NewGuid()));
  }

  [Theory]
  [InlineData(VacancyStage.Targeted)]
  [InlineData(VacancyStage.Preparing)]
  public async Task ApplyAsync_Valid_CreatesApplicationAndMovesToApplied(VacancyStage from)
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(from, trackId);
    Clock.UtcNow = Now.AddHours(5);
    var appliedAt = Now.AddHours(3);

    await Service.ApplyAsync(id, from, new ApplyInput(trackId, cvVersionId, ApplicationChannel.Referral, appliedAt, "  hello  "));

    var vacancy = await LoadAsync(id);
    Assert.Equal(VacancyStage.Applied, vacancy.Stage);
    var application = vacancy.Application!;
    Assert.Equal(trackId, application.TrackId);
    Assert.Equal(cvVersionId, application.CvVersionId);
    Assert.Equal(ApplicationChannel.Referral, application.Channel);
    Assert.Equal(appliedAt, application.AppliedAt);
    Assert.Equal("hello", application.CoverLetter);
    var applied = Assert.Single(vacancy.Events, e => e.Type == ApplicationEventType.StageChanged && e.ToStage == VacancyStage.Applied);
    Assert.Equal(from, applied.FromStage);
  }

  [Fact]
  public async Task ApplyAsync_BlankCoverLetter_StoresNull()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    await Service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, cvVersionId, coverLetter: "   "));

    Assert.Null((await LoadAsync(id)).Application!.CoverLetter);
  }

  [Fact]
  public async Task ApplyAsync_AppliedAtEqualToNow_IsAccepted()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    await Service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, cvVersionId, appliedAt: Now));

    Assert.Equal(VacancyStage.Applied, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task ApplyAsync_TrackNotMatchedToVacancy_FailsOnTrackId()
  {
    var matched = await CreateTrackAsync("Matched");
    var unmatched = await CreateTrackAsync("Unmatched");
    var cvVersionId = await CreatePrimaryCvVersionAsync(unmatched);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, matched);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.ApplyAsync(id, VacancyStage.Preparing, Valid(unmatched, cvVersionId)));

    Assert.Contains("TrackId", exception.Errors.Keys);
    await AssertNothingAppliedAsync(id, VacancyStage.Preparing);
  }

  [Fact]
  public async Task ApplyAsync_UnknownCvVersion_FailsOnCvVersionId()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, Guid.NewGuid())));

    Assert.Contains("CvVersionId", exception.Errors.Keys);
    await AssertNothingAppliedAsync(id, VacancyStage.Preparing);
  }

  [Fact]
  public async Task ApplyAsync_OtherUsersCvVersion_FailsOnCvVersionId()
  {
    var otherUserId = (await PersistenceFixtures.AddUserAsync(Database)).Id;
    var (_, foreignVersionId) = await CreateCvAsync("Theirs", "theirs.pdf", otherUserId);
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, foreignVersionId)));

    Assert.Contains("CvVersionId", exception.Errors.Keys);
    await AssertNothingAppliedAsync(id, VacancyStage.Preparing);
  }

  [Fact]
  public async Task ApplyAsync_VersionOfNonPrimaryCv_FailsOnCvVersionId()
  {
    var trackId = await CreateTrackAsync();
    var (primaryDocument, _) = await CreateCvAsync("Primary", "primary.pdf");
    var (_, otherVersionId) = await CreateCvAsync("Other", "other.pdf");
    await MutateTrackAsync(trackId, t => t.PrimaryCvDocumentId = primaryDocument);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, otherVersionId)));

    Assert.Contains(nameof(ApplyInput.CvVersionId), ex.Errors.Keys);
    await AssertNothingAppliedAsync(id, VacancyStage.Preparing);
  }

  [Fact]
  public async Task ApplyAsync_AppliedAtInFuture_FailsOnAppliedAt()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, cvVersionId, appliedAt: Now.AddMinutes(1))));

    Assert.Contains("AppliedAt", exception.Errors.Keys);
    await AssertNothingAppliedAsync(id, VacancyStage.Preparing);
  }

  [Fact]
  public async Task ApplyAsync_AppliedAtBeforeDiscoveryDay_FailsOnAppliedAt()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);
    var discoveredDay = (await LoadAsync(id)).DiscoveredAt.Date;

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, cvVersionId, appliedAt: discoveredDay.AddSeconds(-1))));

    Assert.Contains("AppliedAt", exception.Errors.Keys);
    await AssertNothingAppliedAsync(id, VacancyStage.Preparing);
  }

  [Fact]
  public async Task ApplyAsync_AppliedAtOnDiscoveryDayStart_IsAccepted()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);
    var discoveredDay = (await LoadAsync(id)).DiscoveredAt.Date;

    await Service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, cvVersionId, appliedAt: discoveredDay));

    Assert.Equal(VacancyStage.Applied, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task ApplyAsync_AppliedAtOnDayBeforeLastTransition_FailsOnAppliedAt()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);
    var lastDay = LastStageChange(await LoadAsync(id)).Date;
    Clock.UtcNow = lastDay.AddDays(3);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, cvVersionId, appliedAt: lastDay.AddDays(-1).AddHours(23))));

    Assert.Contains("AppliedAt", exception.Errors.Keys);
    await AssertNothingAppliedAsync(id, VacancyStage.Preparing);
  }

  [Fact]
  public async Task ApplyAsync_AppliedAtEarlierOnLastTransitionDay_UsesLastTransitionTime()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);
    var last = LastStageChange(await LoadAsync(id));
    Clock.UtcNow = last.AddHours(5);

    await Service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, cvVersionId, appliedAt: last.Date));

    var vacancy = await LoadAsync(id);
    Assert.Equal(last, vacancy.Application!.AppliedAt);
    var applied = Assert.Single(vacancy.Events, e => e.ToStage == VacancyStage.Applied);
    Assert.Equal(last, applied.OccurredAt);
    var ordered = vacancy.Events.Where(e => e.Type == ApplicationEventType.StageChanged).OrderBy(e => e.OccurredAt).Select(e => e.ToStage);
    Assert.Equal(VacancyStage.Applied, ordered.Last());
  }

  [Fact]
  public async Task ApplyAsync_StaleExpectedStage_ThrowsValidationAndAppliesNothing()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.ApplyAsync(id, VacancyStage.Targeted, Valid(trackId, cvVersionId)));

    await AssertNothingAppliedAsync(id, VacancyStage.Preparing);
  }

  [Fact]
  public async Task ApplyAsync_FromInterviewing_ThrowsValidation()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Interviewing, trackId);

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.ApplyAsync(id, VacancyStage.Interviewing, Valid(trackId, cvVersionId)));

    Assert.Equal(VacancyStage.Interviewing, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task ApplyAsync_UnknownVacancy_ThrowsKeyNotFound()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);

    await Assert.ThrowsAsync<KeyNotFoundException>(
      () => Service.ApplyAsync(Guid.NewGuid(), VacancyStage.Preparing, Valid(trackId, cvVersionId)));
  }

  [Theory]
  [InlineData(VacancyStage.Applied, ApplicationOutcome.Rejected)]
  [InlineData(VacancyStage.Interviewing, ApplicationOutcome.Offer)]
  [InlineData(VacancyStage.Applied, ApplicationOutcome.Withdrawn)]
  [InlineData(VacancyStage.Interviewing, ApplicationOutcome.Ghosted)]
  public async Task CloseAsync_FromApplicationStage_ClosesWithOutcomeAndStageEvent(VacancyStage from, ApplicationOutcome outcome)
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(from, trackId);
    Clock.UtcNow = Now.AddHours(3);

    await Service.CloseAsync(id, from, outcome);

    var vacancy = await LoadAsync(id);
    Assert.Equal(VacancyStage.Closed, vacancy.Stage);
    Assert.Equal(outcome, vacancy.Application!.Outcome);
    var last = vacancy.Events.Where(e => e.Type == ApplicationEventType.StageChanged).OrderBy(e => e.OccurredAt).Last();
    Assert.Equal(from, last.FromStage);
    Assert.Equal(VacancyStage.Closed, last.ToStage);
  }

  [Fact]
  public async Task CloseAsync_FromTargeted_ThrowsValidationAndKeepsStage()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Targeted, trackId);

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CloseAsync(id, VacancyStage.Targeted, ApplicationOutcome.Rejected));

    Assert.Equal(VacancyStage.Targeted, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task CloseAsync_StaleExpectedStage_ThrowsValidationAndKeepsStage()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Interviewing, trackId);

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CloseAsync(id, VacancyStage.Applied, ApplicationOutcome.Rejected));

    var vacancy = await LoadAsync(id);
    Assert.Equal(VacancyStage.Interviewing, vacancy.Stage);
    Assert.Null(vacancy.Application!.Outcome);
  }

  [Fact]
  public async Task CloseAsync_UnknownVacancy_ThrowsKeyNotFound()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(
      () => Service.CloseAsync(Guid.NewGuid(), VacancyStage.Applied, ApplicationOutcome.Rejected));
  }

  private static DateTime LastStageChange(Vacancy vacancy)
  {
    return vacancy.Events.Where(e => e.Type == ApplicationEventType.StageChanged).Max(e => e.OccurredAt);
  }

  private async Task SetMaturationDaysAsync(int days)
  {
    await using var context = Database.CreateContext(SeedData.OwnerId);
    var goal = await context.SearchGoals.SingleAsync();
    goal.MaturationDays = days;
    await context.SaveChangesAsync();
  }

  private static ApplyInput Valid(Guid trackId, Guid cvVersionId, DateTime? appliedAt = null, string? coverLetter = null)
  {
    return new ApplyInput(trackId, cvVersionId, ApplicationChannel.Website, appliedAt ?? Now.AddHours(-1), coverLetter);
  }

  private async Task AssertNothingAppliedAsync(Guid vacancyId, VacancyStage expectedStage)
  {
    var vacancy = await LoadAsync(vacancyId);
    Assert.Equal(expectedStage, vacancy.Stage);
    Assert.Null(vacancy.Application);
    await using var context = Database.CreateContext(SeedData.OwnerId);
    Assert.Equal(0, await context.JobApplications.CountAsync());
  }

  [Fact]
  public async Task ApplyAsync_MoscowLocalMidnightOfLastTransitionDay_UsesLastTransitionTime()
  {
    var moscow = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");
    var service = ServiceFor(SeedData.OwnerId, moscow);
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);
    var last = LastStageChange(await LoadAsync(id));
    Clock.UtcNow = last.AddDays(2);
    var localMidnight = TimeZoneInfo.ConvertTimeToUtc(TimeZoneInfo.ConvertTimeFromUtc(last, moscow).Date, moscow);

    await service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, cvVersionId, appliedAt: localMidnight));

    Assert.Equal(last, (await LoadAsync(id)).Application!.AppliedAt);
  }

  [Fact]
  public async Task ApplyAsync_MoscowDayBeforeLastTransitionDay_FailsOnAppliedAt()
  {
    var moscow = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");
    var service = ServiceFor(SeedData.OwnerId, moscow);
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);
    var last = LastStageChange(await LoadAsync(id));
    Clock.UtcNow = last.AddDays(2);
    var localMidnight = TimeZoneInfo.ConvertTimeToUtc(TimeZoneInfo.ConvertTimeFromUtc(last, moscow).Date, moscow);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => service.ApplyAsync(id, VacancyStage.Preparing, Valid(trackId, cvVersionId, appliedAt: localMidnight.AddSeconds(-1))));

    Assert.Contains("AppliedAt", exception.Errors.Keys);
  }
}
