using Karajob.Application.Common;
using Karajob.Application.Users;
using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Vacancies;

public class VacancyServiceMoveVacancyTests : VacancyServiceFixture
{
  [Fact]
  public async Task MoveVacancyAsync_InboxToTargetedWithExistingMatches_MovesAndKeepsScores()
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input());
    await Service.SetMatchAsync(vacancy.Id, trackId, 82, "Fits");

    var result = await Service.MoveVacancyAsync(vacancy.Id, new VacancyMoveInput(VacancyStage.Targeted));

    Assert.Equal(new VacancyMoveResult(vacancy.Id, VacancyStage.Inbox, VacancyStage.Targeted), result);
    var stored = await LoadAsync(vacancy.Id);
    Assert.Equal(VacancyStage.Targeted, stored.Stage);
    var match = Assert.Single(stored.Matches);
    Assert.Equal(82, match.Score);
    Assert.Equal("Fits", match.Rationale);
  }

  [Fact]
  public async Task MoveVacancyAsync_InboxToTargetedWithTrackIds_ReplacesMatches()
  {
    var old = await CreateTrackAsync("Old");
    var chosen = await CreateTrackAsync("Chosen");
    var vacancy = await Service.CreateAsync(Input(trackIds: [old]));

    await Service.MoveVacancyAsync(vacancy.Id, new VacancyMoveInput(VacancyStage.Targeted, TrackIds: [chosen]));

    var stored = await LoadAsync(vacancy.Id);
    Assert.Equal(VacancyStage.Targeted, stored.Stage);
    Assert.Equal([chosen], stored.Matches.Select(m => m.TrackId));
  }

  [Fact]
  public async Task MoveVacancyAsync_InboxToTargetedWithoutAnyMatches_ThrowsValidationFailed()
  {
    var vacancy = await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.MoveVacancyAsync(vacancy.Id, new VacancyMoveInput(VacancyStage.Targeted)));

    Assert.Equal(VacancyStage.Inbox, (await LoadAsync(vacancy.Id)).Stage);
  }

  [Fact]
  public async Task MoveVacancyAsync_InboxToTargetedWithEmptyTrackIdsAndNoMatches_ThrowsValidationFailed()
  {
    var vacancy = await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.MoveVacancyAsync(vacancy.Id, new VacancyMoveInput(VacancyStage.Targeted, TrackIds: [])));
  }

  [Fact]
  public async Task MoveVacancyAsync_TargetedWithUnknownTrackId_ThrowsValidationFailed()
  {
    var vacancy = await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.MoveVacancyAsync(vacancy.Id, new VacancyMoveInput(VacancyStage.Targeted, TrackIds: [Guid.NewGuid()])));

    Assert.Equal(VacancyStage.Inbox, (await LoadAsync(vacancy.Id)).Stage);
  }

  [Fact]
  public async Task MoveVacancyAsync_InboxToTargeted_WritesStageChangedEvent()
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input(trackIds: [trackId]));

    await Service.MoveVacancyAsync(vacancy.Id, new VacancyMoveInput(VacancyStage.Targeted));

    var stageEvent = Assert.Single((await LoadAsync(vacancy.Id)).Events);
    Assert.Equal(ApplicationEventType.StageChanged, stageEvent.Type);
    Assert.Equal(VacancyStage.Inbox, stageEvent.FromStage);
    Assert.Equal(VacancyStage.Targeted, stageEvent.ToStage);
  }

  [Fact]
  public async Task MoveVacancyAsync_DismissedToTargetedWithTrackIds_MovesAndClearsReason()
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input());
    await MutateAsync(vacancy.Id, v => v.Dismiss(DismissReason.WrongStack, null, Now.AddHours(1)));

    var result = await Service.MoveVacancyAsync(vacancy.Id, new VacancyMoveInput(VacancyStage.Targeted, TrackIds: [trackId]));

    Assert.Equal(VacancyStage.Dismissed, result.From);
    Assert.Equal(VacancyStage.Targeted, result.To);
    var stored = await LoadAsync(vacancy.Id);
    Assert.Equal(VacancyStage.Targeted, stored.Stage);
    Assert.Null(stored.DismissReason);
    Assert.Equal([trackId], stored.Matches.Select(m => m.TrackId));
  }

  [Fact]
  public async Task MoveVacancyAsync_TargetedToPreparing_Moves()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Targeted, trackId);

    var result = await Service.MoveVacancyAsync(id, new VacancyMoveInput(VacancyStage.Preparing));

    Assert.Equal(new VacancyMoveResult(id, VacancyStage.Targeted, VacancyStage.Preparing), result);
    Assert.Equal(VacancyStage.Preparing, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task MoveVacancyAsync_PreparingToTargeted_Moves()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    var result = await Service.MoveVacancyAsync(id, new VacancyMoveInput(VacancyStage.Targeted));

    Assert.Equal(new VacancyMoveResult(id, VacancyStage.Preparing, VacancyStage.Targeted), result);
    Assert.Equal(VacancyStage.Targeted, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task MoveVacancyAsync_TargetedToPreparing_WritesStageChangedEventWithFromAndTo()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Targeted, trackId);

    await Service.MoveVacancyAsync(id, new VacancyMoveInput(VacancyStage.Preparing));

    var events = (await LoadAsync(id)).Events;
    Assert.Contains(events, e =>
      e.Type == ApplicationEventType.StageChanged
      && e.FromStage == VacancyStage.Targeted
      && e.ToStage == VacancyStage.Preparing);
  }

  [Theory]
  [InlineData(VacancyStage.Inbox)]
  [InlineData(VacancyStage.Targeted)]
  [InlineData(VacancyStage.Preparing)]
  [InlineData(VacancyStage.Closed)]
  public async Task MoveVacancyAsync_TargetApplied_ThrowsValidationFailed(VacancyStage startStage)
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(startStage, trackId);

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.MoveVacancyAsync(id, new VacancyMoveInput(VacancyStage.Applied)));

    Assert.Equal(startStage, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task MoveVacancyAsync_DismissWithReason_DismissesAndStoresReasonAndComment()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Targeted, trackId);

    var result = await Service.MoveVacancyAsync(
      id,
      new VacancyMoveInput(VacancyStage.Dismissed, Reason: DismissReason.WrongSalary, Comment: "Too low"));

    Assert.Equal(new VacancyMoveResult(id, VacancyStage.Targeted, VacancyStage.Dismissed), result);
    var stored = await LoadAsync(id);
    Assert.Equal(VacancyStage.Dismissed, stored.Stage);
    Assert.Equal(DismissReason.WrongSalary, stored.DismissReason);
    var dismissEvent = Assert.Single(stored.Events, e => e.ToStage == VacancyStage.Dismissed);
    Assert.Equal(VacancyStage.Targeted, dismissEvent.FromStage);
    Assert.Equal("Too low", dismissEvent.Note);
  }

  [Fact]
  public async Task MoveVacancyAsync_DismissFromInbox_Works()
  {
    var vacancy = await Service.CreateAsync(Input());

    var result = await Service.MoveVacancyAsync(
      vacancy.Id,
      new VacancyMoveInput(VacancyStage.Dismissed, Reason: DismissReason.WrongRole));

    Assert.Equal(VacancyStage.Inbox, result.From);
    Assert.Equal(VacancyStage.Dismissed, result.To);
  }

  [Fact]
  public async Task MoveVacancyAsync_DismissWithoutReason_ThrowsValidationFailed()
  {
    var vacancy = await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.MoveVacancyAsync(vacancy.Id, new VacancyMoveInput(VacancyStage.Dismissed)));

    Assert.Equal(VacancyStage.Inbox, (await LoadAsync(vacancy.Id)).Stage);
  }

  [Theory]
  [InlineData(VacancyStage.Applied)]
  [InlineData(VacancyStage.Interviewing)]
  public async Task MoveVacancyAsync_CloseWithOutcome_ClosesAndSetsOutcome(VacancyStage startStage)
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(startStage, trackId);

    var result = await Service.MoveVacancyAsync(
      id,
      new VacancyMoveInput(VacancyStage.Closed, Outcome: ApplicationOutcome.Ghosted));

    Assert.Equal(new VacancyMoveResult(id, startStage, VacancyStage.Closed), result);
    var stored = await LoadAsync(id);
    Assert.Equal(VacancyStage.Closed, stored.Stage);
    Assert.Equal(ApplicationOutcome.Ghosted, stored.Application!.Outcome);
    Assert.Contains(stored.Events, e => e.FromStage == startStage && e.ToStage == VacancyStage.Closed);
  }

  [Fact]
  public async Task MoveVacancyAsync_CloseWithoutOutcome_ThrowsValidationFailed()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Applied, trackId);

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.MoveVacancyAsync(id, new VacancyMoveInput(VacancyStage.Closed)));

    Assert.Equal(VacancyStage.Applied, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task MoveVacancyAsync_AppliedToInterviewing_Moves()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Applied, trackId);

    var result = await Service.MoveVacancyAsync(id, new VacancyMoveInput(VacancyStage.Interviewing));

    Assert.Equal(new VacancyMoveResult(id, VacancyStage.Applied, VacancyStage.Interviewing), result);
  }

  [Fact]
  public async Task MoveVacancyAsync_ClosedToInterviewing_ReopensAndClearsOutcome()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Closed, trackId, outcome: ApplicationOutcome.Rejected);

    var result = await Service.MoveVacancyAsync(id, new VacancyMoveInput(VacancyStage.Interviewing));

    Assert.Equal(new VacancyMoveResult(id, VacancyStage.Closed, VacancyStage.Interviewing), result);
    var stored = await LoadAsync(id);
    Assert.Equal(VacancyStage.Interviewing, stored.Stage);
    Assert.Null(stored.Application!.Outcome);
  }

  [Fact]
  public async Task MoveVacancyAsync_InterviewingToClosedToInterviewing_WritesStageEventsForBothMoves()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Interviewing, trackId);

    await Service.MoveVacancyAsync(id, new VacancyMoveInput(VacancyStage.Closed, Outcome: ApplicationOutcome.Withdrawn));
    await Service.MoveVacancyAsync(id, new VacancyMoveInput(VacancyStage.Interviewing));

    var events = (await LoadAsync(id)).Events;
    Assert.Contains(events, e => e.FromStage == VacancyStage.Interviewing && e.ToStage == VacancyStage.Closed);
    Assert.Contains(events, e => e.FromStage == VacancyStage.Closed && e.ToStage == VacancyStage.Interviewing);
  }

  [Theory]
  [InlineData(VacancyStage.Inbox, VacancyStage.Interviewing)]
  [InlineData(VacancyStage.Targeted, VacancyStage.Interviewing)]
  [InlineData(VacancyStage.Targeted, VacancyStage.Inbox)]
  [InlineData(VacancyStage.Preparing, VacancyStage.Interviewing)]
  public async Task MoveVacancyAsync_TransitionNotAllowedByRules_ThrowsValidationFailed(VacancyStage from, VacancyStage to)
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(from, trackId);

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.MoveVacancyAsync(id, new VacancyMoveInput(to)));

    Assert.Equal(from, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task MoveVacancyAsync_InvalidTransition_WritesNoEvent()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Targeted, trackId);
    var before = (await LoadAsync(id)).Events.Count;

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.MoveVacancyAsync(id, new VacancyMoveInput(VacancyStage.Interviewing)));

    Assert.Equal(before, (await LoadAsync(id)).Events.Count);
  }

  [Fact]
  public async Task MoveVacancyAsync_UnknownVacancy_ThrowsKeyNotFound()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(
      () => Service.MoveVacancyAsync(Guid.NewGuid(), new VacancyMoveInput(VacancyStage.Targeted)));
  }

  [Fact]
  public async Task MoveVacancyAsync_AnotherUsersVacancy_ThrowsKeyNotFound()
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input(trackIds: [trackId]));
    var stranger = ServiceFor(await CreateProfileAsync());

    await Assert.ThrowsAsync<KeyNotFoundException>(
      () => stranger.MoveVacancyAsync(vacancy.Id, new VacancyMoveInput(VacancyStage.Targeted)));
  }

  private async Task<Guid> CreateProfileAsync()
  {
    var profile = await TestDbContextFactory.CreateUserService(Database, SeedData.OwnerId, Clock)
      .CreateAsync(new UserInput("Second", "#26a69a"));
    return profile.Id;
  }

  [Fact]
  public async Task MoveVacancyAsync_UndefinedOutcome_FailsAndKeepsStage()
  {
    var vacancy = await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.MoveVacancyAsync(
      vacancy.Id,
      new VacancyMoveInput(VacancyStage.Closed, Outcome: (ApplicationOutcome)99)));

    Assert.Equal(VacancyStage.Inbox, (await Service.FindAsync(vacancy.Id))!.Stage);
  }

  [Fact]
  public async Task MoveVacancyAsync_UndefinedDismissReason_Fails()
  {
    var vacancy = await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.MoveVacancyAsync(
      vacancy.Id,
      new VacancyMoveInput(VacancyStage.Dismissed, Reason: (DismissReason)99)));
  }

  [Fact]
  public async Task MoveVacancyAsync_TrackIdsOutsideBoardEntry_Fails()
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input(trackIds: [trackId]));
    await Service.MoveVacancyAsync(vacancy.Id, new VacancyMoveInput(VacancyStage.Targeted));

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.MoveVacancyAsync(
      vacancy.Id,
      new VacancyMoveInput(VacancyStage.Preparing, TrackIds: [trackId])));
  }

  [Fact]
  public async Task MoveVacancyAsync_CommentWithoutDismissal_Fails()
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input(trackIds: [trackId]));

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.MoveVacancyAsync(
      vacancy.Id,
      new VacancyMoveInput(VacancyStage.Targeted, Comment: "ignored?")));
  }
}
