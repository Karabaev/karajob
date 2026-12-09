using Karajob.Application.Common;
using Karajob.Application.Users;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Vacancies;

public class VacancyServiceSetMatchTests : VacancyServiceFixture
{
  [Fact]
  public async Task SetMatchAsync_NewMatch_ReturnsCreatedResultWithAiAuthor()
  {
    var trackId = await CreateTrackAsync("Unity RU");
    var vacancy = await Service.CreateAsync(Input());

    var result = await Service.SetMatchAsync(vacancy.Id, trackId, 80, "Good stack fit");

    Assert.Equal(vacancy.Id, result.VacancyId);
    Assert.Equal(trackId, result.TrackId);
    Assert.Equal("Unity RU", result.TrackName);
    Assert.Equal(80, result.Score);
    Assert.Equal("Good stack fit", result.Rationale);
    Assert.Equal(MatchAuthor.Ai, result.MatchedBy);
    Assert.True(result.Created);
  }

  [Fact]
  public async Task SetMatchAsync_NewMatch_PersistsScoreRationaleAndAuthor()
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input());

    await Service.SetMatchAsync(vacancy.Id, trackId, 55, "Partial fit");

    var stored = await LoadAsync(vacancy.Id);
    var match = Assert.Single(stored.Matches);
    Assert.Equal(trackId, match.TrackId);
    Assert.Equal(55, match.Score);
    Assert.Equal("Partial fit", match.Rationale);
    Assert.Equal(MatchAuthor.Ai, match.MatchedBy);
  }

  [Fact]
  public async Task SetMatchAsync_ExistingMatch_UpdatesInPlaceAndReportsNotCreated()
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input());
    await Service.SetMatchAsync(vacancy.Id, trackId, 40, "First take");

    var result = await Service.SetMatchAsync(vacancy.Id, trackId, 90, "Second take");

    Assert.False(result.Created);
    var stored = await LoadAsync(vacancy.Id);
    var match = Assert.Single(stored.Matches);
    Assert.Equal(90, match.Score);
    Assert.Equal("Second take", match.Rationale);
  }

  [Fact]
  public async Task SetMatchAsync_HumanMatchedTrack_OverwritesAuthorWithAi()
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input(trackIds: [trackId]));

    var result = await Service.SetMatchAsync(vacancy.Id, trackId, 70, "Scored");

    Assert.False(result.Created);
    Assert.Equal(MatchAuthor.Ai, Assert.Single((await LoadAsync(vacancy.Id)).Matches).MatchedBy);
  }

  [Fact]
  public async Task SetMatchAsync_SecondTrack_KeepsExistingMatches()
  {
    var first = await CreateTrackAsync("First");
    var second = await CreateTrackAsync("Second");
    var vacancy = await Service.CreateAsync(Input(trackIds: [first]));

    await Service.SetMatchAsync(vacancy.Id, second, 60, "Also fits");

    var stored = await LoadAsync(vacancy.Id);
    Assert.Equal(new[] { first, second }.Order(), stored.Matches.Select(m => m.TrackId).Order());
  }

  [Theory]
  [InlineData(0)]
  [InlineData(100)]
  public async Task SetMatchAsync_BoundaryScore_IsAccepted(int score)
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input());

    var result = await Service.SetMatchAsync(vacancy.Id, trackId, score, "Edge");

    Assert.Equal(score, result.Score);
  }

  [Theory]
  [InlineData(-1)]
  [InlineData(101)]
  public async Task SetMatchAsync_ScoreOutOfRange_ThrowsValidationFailedAndStoresNothing(int score)
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.SetMatchAsync(vacancy.Id, trackId, score, "Bad"));

    Assert.Empty((await LoadAsync(vacancy.Id)).Matches);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public async Task SetMatchAsync_BlankRationale_ThrowsValidationFailed(string rationale)
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.SetMatchAsync(vacancy.Id, trackId, 50, rationale));
  }

  [Fact]
  public async Task SetMatchAsync_UnknownTrack_ThrowsValidationFailed()
  {
    var vacancy = await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.SetMatchAsync(vacancy.Id, Guid.NewGuid(), 50, "Why"));
  }

  [Fact]
  public async Task SetMatchAsync_AnotherUsersTrack_ThrowsValidationFailed()
  {
    var strangerTrack = await CreateTrackAsync("Theirs", userId: await CreateProfileAsync());
    var vacancy = await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.SetMatchAsync(vacancy.Id, strangerTrack, 50, "Why"));
  }

  [Fact]
  public async Task SetMatchAsync_DisabledTrackNotYetMatched_ThrowsValidationFailed()
  {
    var disabled = await CreateTrackAsync("Off", status: TrackStatus.Disabled);
    var vacancy = await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.SetMatchAsync(vacancy.Id, disabled, 50, "Why"));

    Assert.Empty((await LoadAsync(vacancy.Id)).Matches);
  }

  [Fact]
  public async Task SetMatchAsync_DisabledTrackAlreadyMatched_UpdatesMatch()
  {
    var trackId = await CreateTrackAsync("Soon off");
    var vacancy = await Service.CreateAsync(Input(trackIds: [trackId]));
    await MutateTrackAsync(trackId, t => t.Status = TrackStatus.Disabled);

    var result = await Service.SetMatchAsync(vacancy.Id, trackId, 30, "Still scored");

    Assert.False(result.Created);
    Assert.Equal(30, result.Score);
  }

  [Fact]
  public async Task SetMatchAsync_UnknownVacancy_ThrowsKeyNotFound()
  {
    var trackId = await CreateTrackAsync();

    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.SetMatchAsync(Guid.NewGuid(), trackId, 50, "Why"));
  }

  [Fact]
  public async Task SetMatchAsync_AnotherUsersVacancy_ThrowsKeyNotFound()
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input());
    var stranger = ServiceFor(await CreateProfileAsync());

    await Assert.ThrowsAsync<KeyNotFoundException>(() => stranger.SetMatchAsync(vacancy.Id, trackId, 50, "Why"));
  }

  private async Task<Guid> CreateProfileAsync()
  {
    var profile = await TestDbContextFactory.CreateUserService(Database, SeedData.OwnerId, Clock)
      .CreateAsync(new UserInput("Second", "#26a69a"));
    return profile.Id;
  }

  [Fact]
  public async Task SetMatchAsync_TrackRoleDoesNotFitVacancy_FailsWithTrackError()
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input(roleId: SeedData.UnrealDeveloperRoleId));

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.SetMatchAsync(vacancy.Id, trackId, 50, "Wrong engine"));

    Assert.Contains("trackId", ex.Errors.Keys);
  }
}
