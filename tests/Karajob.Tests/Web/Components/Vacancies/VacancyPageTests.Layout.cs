using Bunit;
using Karajob.Domain.Vacancies;
using Karajob.Web.Components.Vacancies;
using AngleSharp.Dom;

namespace Karajob.Tests.Web.Components.Vacancies;

public partial class VacancyPageTests
{
  [Fact]
  public async Task Render_Page_HeaderHasTitleStageTracksCoverLetterButton()
  {
    var cut = await RenderVacancyPageAsync();

    var header = cut.Find(".vacancy-header");
    Assert.NotNull(header.QuerySelector(".vacancy-title"));
    Assert.NotNull(header.QuerySelector(".vacancy-stage"));
    Assert.NotNull(header.QuerySelector(".vacancy-tracks"));
    Assert.NotNull(header.QuerySelector(".vacancy-cover-letter-button"));
  }

  [Fact]
  public async Task Render_PageWithTitle_HasNoStaticVacancyHeadingAndTitleIsInHeader()
  {
    var cut = await RenderVacancyPageAsync(Input("https://example.com/jobs/1", title: "Senior Unity Dev"));

    Assert.DoesNotContain(cut.FindAll("h1"), h => h.TextContent.Trim() == "Vacancy");
    Assert.Equal("Senior Unity Dev", cut.Find(".vacancy-header .vacancy-title .inline-text-display").TextContent.Trim());
  }

  [Fact]
  public async Task Render_Page_LeftColumnHoldsUrlDescriptionNotesMatchesTimelineInOrder()
  {
    var cut = await RenderVacancyPageAsync();

    var main = cut.Find(".vacancy-main");
    AssertInOrder(main, ".vacancy-url", ".vacancy-description", ".vacancy-notes", ".vacancy-matches", ".vacancy-timeline");
  }

  [Fact]
  public async Task Render_VacancyWithSimilarOne_ShowsSimilarBlockInLeftColumnUnderTimeline()
  {
    var cut = await RenderWithSimilarAsync("Senior Unity Dev");

    cut.WaitForElement(".vacancy-similar");

    AssertInOrder(cut.Find(".vacancy-main"), ".vacancy-timeline", ".vacancy-similar");
  }

  [Fact]
  public async Task Render_Page_RightColumnHoldsRoleCompanyLanguageLocationFormatBoardPlatformsEnginesSalaryInOrder()
  {
    var cut = await RenderVacancyPageAsync();

    var side = cut.Find(".vacancy-side");
    AssertInOrder(
      side,
      ".vacancy-role",
      ".vacancy-company",
      ".vacancy-language",
      ".vacancy-location",
      ".vacancy-format-remote",
      ".vacancy-job-board",
      ".vacancy-platforms",
      ".vacancy-engines",
      ".vacancy-salary-min");
    Assert.NotNull(side.QuerySelector(".vacancy-format-hybrid"));
    Assert.NotNull(side.QuerySelector(".vacancy-format-onsite"));
    Assert.NotNull(side.QuerySelector(".vacancy-format-relocation"));
    Assert.NotNull(side.QuerySelector(".vacancy-salary-max"));
    Assert.NotNull(side.QuerySelector(".vacancy-salary-currency"));
  }

  [Fact]
  public async Task Render_Page_ColumnsDoNotShareFieldsAndStaySeparateFromHeader()
  {
    var cut = await RenderVacancyPageAsync();

    var main = cut.Find(".vacancy-main");
    var side = cut.Find(".vacancy-side");
    Assert.Null(side.QuerySelector(".vacancy-url, .vacancy-description, .vacancy-notes, .vacancy-timeline"));
    Assert.Null(main.QuerySelector(".vacancy-role, .vacancy-company, .vacancy-salary-min, .vacancy-platforms"));
    Assert.Null(cut.Find(".vacancy-header").QuerySelector(".vacancy-main, .vacancy-side"));
  }

  [Fact]
  public async Task Render_Page_HasNoLegacyDraftFieldOrCoverLetterBlock()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { CoverLetterDraft = "draft" });

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForElement(".vacancy-url");
    Assert.Empty(cut.FindAll(".vacancy-cover-letter-draft"));
    Assert.Empty(cut.FindAll(".vacancy-cover-letter"));
  }

  [Fact]
  public async Task Render_AppliedVacancyWithLetter_HasNoCoverLetterBlockInColumns()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Applied, trackId, "https://example.com/jobs/letter", coverLetter: "Hello");

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));

    cut.WaitForElement(".vacancy-url");
    Assert.Empty(cut.FindAll(".vacancy-cover-letter, .cover-letter-text"));
  }

  private static void AssertInOrder(IElement container, params string[] selectors)
  {
    var all = container.QuerySelectorAll("*").ToList();
    var positions = selectors.Select(selector =>
    {
      var element = container.QuerySelector(selector);
      Assert.True(element is not null, $"Expected '{selector}' inside '{container.ClassName}'.");
      return all.IndexOf(element!);
    }).ToList();

    Assert.Equal(positions.Order().ToList(), positions);
    Assert.Equal(positions.Count, positions.Distinct().Count());
  }
}
