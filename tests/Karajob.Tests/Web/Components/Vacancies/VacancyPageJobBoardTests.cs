using Bunit;
using Karajob.Application.JobBoards;
using Karajob.Web.Components.Vacancies;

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
}
