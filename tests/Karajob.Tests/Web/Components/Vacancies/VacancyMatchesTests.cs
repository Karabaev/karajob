using Bunit;
using Karajob.Application.Vacancies;
using Karajob.Domain.Vacancies;
using Karajob.Web.Components.Vacancies;

namespace Karajob.Tests.Web.Components.Vacancies;

public class VacancyMatchesTests : VacancyWebFixture
{
  [Fact]
  public void Render_OneMatch_ShowsTrackNameScoreAndRationale()
  {
    var cut = RenderMatches(Match("Unity RU", 82, "Strong stack fit", MatchAuthor.Ai));

    var item = Assert.Single(cut.FindAll(".vacancy-match"));
    Assert.Contains("Unity RU", item.TextContent);
    Assert.Contains("82", cut.Find(".vacancy-match-score").TextContent);
    Assert.Contains("Strong stack fit", cut.Find(".vacancy-match-rationale").TextContent);
  }

  [Fact]
  public void Render_TwoMatches_RendersAnItemForEach()
  {
    var cut = RenderMatches(
      Match("First", 10, "a", MatchAuthor.Ai),
      Match("Second", 20, "b", MatchAuthor.Human));

    var items = cut.FindAll(".vacancy-match");
    Assert.Equal(2, items.Count);
    Assert.Contains("First", items[0].TextContent);
    Assert.Contains("Second", items[1].TextContent);
  }

  [Theory]
  [InlineData(MatchAuthor.Ai, "AI")]
  [InlineData(MatchAuthor.Scanner, "Scanner")]
  [InlineData(MatchAuthor.Human, "Human")]
  public void Render_Author_ShowsLocalizedAuthorLabel(MatchAuthor author, string expected)
  {
    var cut = RenderMatches(Match("Unity RU", 50, "why", author));

    Assert.Equal(expected, cut.Find(".vacancy-match-author").TextContent.Trim());
  }

  [Fact]
  public void Render_MatchWithoutScoreAndRationale_ShowsTrackNameWithoutScoreOrRationale()
  {
    var cut = RenderMatches(new VacancyMatchInfo(Guid.NewGuid(), "Unity RU", null, null, MatchAuthor.Human));

    var item = Assert.Single(cut.FindAll(".vacancy-match"));
    Assert.Contains("Unity RU", item.TextContent);
    Assert.Empty(cut.FindAll(".vacancy-match-score"));
    Assert.Empty(cut.FindAll(".vacancy-match-rationale"));
  }

  [Fact]
  public void Render_NoItems_ShowsEmptyState()
  {
    var cut = RenderMatches();

    Assert.NotEmpty(cut.FindAll(".vacancy-matches-empty"));
    Assert.Empty(cut.FindAll(".vacancy-match"));
  }

  [Fact]
  public void Render_WithItems_HidesEmptyState()
  {
    var cut = RenderMatches(Match("Unity RU", 50, "why", MatchAuthor.Ai));

    Assert.Empty(cut.FindAll(".vacancy-matches-empty"));
  }

  private IRenderedComponent<VacancyMatches> RenderMatches(params VacancyMatchInfo[] items)
  {
    return Context.Render<VacancyMatches>(p => p.Add(c => c.Items, items));
  }

  private static VacancyMatchInfo Match(string trackName, int score, string rationale, MatchAuthor author)
  {
    return new VacancyMatchInfo(Guid.NewGuid(), trackName, score, rationale, author);
  }
}
