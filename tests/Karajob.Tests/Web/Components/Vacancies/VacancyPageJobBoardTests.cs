using Bunit;
using Karajob.Application.JobBoards;
using Karajob.Web.Components.Vacancies;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Vacancies;

public class VacancyPageJobBoardTests : VacancyWebFixture
{
  [Fact]
  public void Render_NewVacancy_HasSourceBoardSelect()
  {
    var cut = Context.Render<VacancyPage>();

    cut.WaitForElement(".vacancy-job-board");
  }

  [Fact]
  public async Task Render_VacancyWithJobBoard_ShowsBoardNameInSelect()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("Head Hunter", "https://hh.ru", null));
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", jobBoardId: board.Id));

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal("Head Hunter", cut.Find(".vacancy-job-board input").GetAttribute("value")));
  }

  [Fact]
  public async Task Render_VacancyWithoutJobBoard_SelectHasNoBoardName()
  {
    await JobBoards.CreateAsync(new JobBoardInput("Head Hunter", "https://hh.ru", null));
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForElement(".vacancy-job-board");
    Assert.NotEqual("Head Hunter", cut.Find(".vacancy-job-board input").GetAttribute("value"));
  }

  [Fact]
  public async Task Save_ExistingVacancyWithJobBoard_KeepsJobBoard()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("Head Hunter", "https://hh.ru", null));
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", title: "Old", jobBoardId: board.Id));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Equal("Old", cut.Find(".vacancy-title input").GetAttribute("value")));
    cut.Find(".vacancy-title input").Change("New");

    cut.Find(".vacancy-save").Click();

    var deadline = DateTime.UtcNow.AddSeconds(5);
    var found = await Vacancies.FindAsync(created.Id);
    while (DateTime.UtcNow < deadline && found!.Title != "New")
    {
      await Task.Delay(50);
      found = await Vacancies.FindAsync(created.Id);
    }

    Assert.Equal("New", found!.Title);
    Assert.Equal(board.Id, found.JobBoardId);
  }

  [Theory]
  [InlineData("head HUN")]
  [InlineData("HH.RU")]
  public async Task SearchFunc_TextMatchingNameOrUrlInAnyCase_ReturnsOnlyMatchingBoard(string text)
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("Head Hunter", "https://hh.ru", null));
    await JobBoards.CreateAsync(new JobBoardInput("LinkedIn", "https://linkedin.com/jobs", null));
    var cut = Context.Render<VacancyPage>();
    var autocomplete = JobBoardAutocomplete(cut);

    var found = await autocomplete.Instance.SearchFunc!(text, CancellationToken.None)!;

    Assert.Equal(board.Id, Assert.Single(found).Id);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  public async Task SearchFunc_EmptyText_ReturnsAllBoards(string? text)
  {
    var boards = await CreateBoardsAsync(12);
    var cut = Context.Render<VacancyPage>();
    var autocomplete = JobBoardAutocomplete(cut);

    var found = await autocomplete.Instance.SearchFunc!(text, CancellationToken.None)!;

    Assert.Equal(boards.Select(b => b.Id).Order(), found.Select(b => b.Id).Order());
  }

  [Fact]
  public void Render_SourceBoardAutocomplete_IsOptionalNonStrictAndUnlimited()
  {
    var cut = Context.Render<VacancyPage>();

    var autocomplete = JobBoardAutocomplete(cut).Instance;

    Assert.Contains("vacancy-job-board", autocomplete.Class);
    Assert.True(autocomplete.Clearable);
    Assert.True(autocomplete.ResetValueOnEmptyText);
    Assert.False(autocomplete.Strict);
    Assert.Null(autocomplete.MaxItems);
  }

  [Fact]
  public async Task OpenMenu_VacancyWithJobBoard_ListsAllBoards()
  {
    var boards = await CreateBoardsAsync(12);
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", jobBoardId: boards[2].Id));
    var popovers = Context.Render<MudPopoverProvider>();
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    var autocomplete = JobBoardAutocomplete(cut);

    await cut.InvokeAsync(() => autocomplete.Instance.OpenMenuAsync());

    popovers.WaitForAssertion(() => Assert.Equal(boards.Count, popovers.FindAll(".mud-popover-open .mud-list-item").Count));
  }

  [Fact]
  public async Task Save_PickedJobBoard_StoresJobBoard()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("Head Hunter", "https://hh.ru", null));
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    var autocomplete = JobBoardAutocomplete(cut);
    await cut.InvokeAsync(() => autocomplete.Instance.ValueChanged.InvokeAsync(board));

    cut.Find(".vacancy-save").Click();

    await cut.WaitForAssertionAsync(async () => Assert.Equal(board.Id, (await Vacancies.FindAsync(created.Id))!.JobBoardId));
  }

  [Fact]
  public async Task Save_ClearedJobBoard_RemovesJobBoard()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("Head Hunter", "https://hh.ru", null));
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", jobBoardId: board.Id));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    var autocomplete = JobBoardAutocomplete(cut);
    await cut.InvokeAsync(() => autocomplete.Instance.ValueChanged.InvokeAsync(null));

    cut.Find(".vacancy-save").Click();

    await cut.WaitForAssertionAsync(async () => Assert.Null((await Vacancies.FindAsync(created.Id))!.JobBoardId));
  }

  [Fact]
  public async Task OpenMenu_Boards_ShowsEachBoardIconBeforeItsName()
  {
    var boards = await CreateBoardsAsync(2);
    var popovers = Context.Render<MudPopoverProvider>();
    var cut = Context.Render<VacancyPage>();
    var autocomplete = JobBoardAutocomplete(cut);

    await cut.InvokeAsync(() => autocomplete.Instance.OpenMenuAsync());

    popovers.WaitForAssertion(() =>
    {
      var items = popovers.FindAll(".mud-popover-open .mud-list-item");
      Assert.Equal(boards.Count, items.Count);
      foreach (var board in boards)
      {
        var item = items.Single(i => i.TextContent.Contains(board.Name));
        Assert.Equal(board.IconUrl, item.QuerySelector("img")?.GetAttribute("src"));
        Assert.True(item.InnerHtml.IndexOf("<img", StringComparison.Ordinal) < item.InnerHtml.IndexOf(board.Name, StringComparison.Ordinal));
      }
    });
  }

  [Fact]
  public async Task Render_VacancyWithJobBoard_ShowsBoardIconInTheField()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("Head Hunter", "https://hh.ru", null));
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", jobBoardId: board.Id));

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal([board.IconUrl], ImageSources(cut)));
  }

  [Fact]
  public async Task PickAndClear_JobBoard_ShowsAndRemovesItsIcon()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("Head Hunter", "https://hh.ru", null));
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    var autocomplete = JobBoardAutocomplete(cut);

    await cut.InvokeAsync(() => autocomplete.Instance.ValueChanged.InvokeAsync(board));

    cut.WaitForAssertion(() => Assert.Equal([board.IconUrl], ImageSources(cut)));

    await cut.InvokeAsync(() => autocomplete.Instance.ValueChanged.InvokeAsync(null));

    cut.WaitForAssertion(() => Assert.Empty(ImageSources(cut)));
  }

  private static IEnumerable<string?> ImageSources(IRenderedComponent<VacancyPage> cut)
  {
    return cut.FindAll("img").Select(i => i.GetAttribute("src")).ToList();
  }

  private static IRenderedComponent<MudAutocomplete<JobBoardListItem>> JobBoardAutocomplete(IRenderedComponent<VacancyPage> cut)
  {
    cut.WaitForElement(".vacancy-job-board");
    return cut.FindComponent<MudAutocomplete<JobBoardListItem>>();
  }

  private async Task<IReadOnlyList<JobBoardListItem>> CreateBoardsAsync(int count)
  {
    var boards = new List<JobBoardListItem>();
    for (var i = 1; i <= count; i++)
    {
      boards.Add(await JobBoards.CreateAsync(new JobBoardInput($"Board {i:00}", $"https://board{i:00}.example.com", null)));
    }

    return boards;
  }
}
