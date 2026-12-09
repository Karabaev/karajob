using Karajob.Domain.Vacancies;

namespace Karajob.Tests.Application.Vacancies;

public class VacancyServiceDetailsMatchesTests : VacancyServiceFixture
{
  [Fact]
  public async Task FindAsync_AiMatch_ReturnsScoreRationaleAuthorAndTrackName()
  {
    var trackId = await CreateTrackAsync("Unity RU");
    var vacancy = await Service.CreateAsync(Input());
    await MutateAsync(vacancy.Id, v => v.SetMatch(trackId, 77, "Fits the stack", MatchAuthor.Ai));

    var found = await Service.FindAsync(vacancy.Id);

    var match = Assert.Single(found!.Matches);
    Assert.Equal(trackId, match.TrackId);
    Assert.Equal("Unity RU", match.TrackName);
    Assert.Equal(77, match.Score);
    Assert.Equal("Fits the stack", match.Rationale);
    Assert.Equal(MatchAuthor.Ai, match.MatchedBy);
  }

  [Fact]
  public async Task FindAsync_HumanMatchWithoutScore_ReturnsNullScoreAndRationale()
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input(trackIds: [trackId]));

    var found = await Service.FindAsync(vacancy.Id);

    var match = Assert.Single(found!.Matches);
    Assert.Null(match.Score);
    Assert.Null(match.Rationale);
    Assert.Equal(MatchAuthor.Human, match.MatchedBy);
  }

  [Fact]
  public async Task FindAsync_NoMatches_ReturnsEmptyList()
  {
    var vacancy = await Service.CreateAsync(Input());

    var found = await Service.FindAsync(vacancy.Id);

    Assert.Empty(found!.Matches);
  }

  [Fact]
  public async Task FindAsync_TwoMatches_ReturnsBothWithOwnTrackNames()
  {
    var first = await CreateTrackAsync("First");
    var second = await CreateTrackAsync("Second");
    var vacancy = await Service.CreateAsync(Input());
    await MutateAsync(vacancy.Id, v =>
    {
      v.SetMatch(first, 10, "a", MatchAuthor.Ai);
      v.SetMatch(second, 20, "b", MatchAuthor.Scanner);
    });

    var found = await Service.FindAsync(vacancy.Id);

    Assert.Equal(
      [("First", 10, MatchAuthor.Ai), ("Second", 20, MatchAuthor.Scanner)],
      found!.Matches.OrderBy(m => m.TrackName).Select(m => (m.TrackName, m.Score!.Value, m.MatchedBy)));
  }
}
