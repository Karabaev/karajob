using Bunit;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Persistence;
using Karajob.Tests.Web.Components.JobBoards;
using Microsoft.AspNetCore.Components;
using JobBoardsPage = Karajob.Web.Components.Pages.JobBoards;

namespace Karajob.Tests.Web.Components.Pages;

// The add/edit dialog and the delete confirmation go through MudBlazor dialogs; their rules are covered at the
// service level (JobBoardServiceTests) so these tests do not depend on the dialog markup.
public class JobBoardsPageTests : JobBoardWebFixture
{
  [Fact]
  public void Page_Always_IsRoutedAtJobBoards()
  {
    var routes = typeof(JobBoardsPage).GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>();

    Assert.Contains(routes, r => r.Template == "/job-boards");
  }

  [Fact]
  public async Task Render_ShowsRowPerBoardWithName()
  {
    await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com"));
    await Service.CreateAsync(Input("Хедхантер", "https://hh.ru"));

    var cut = Context.Render<JobBoardsPage>();

    cut.WaitForAssertion(() =>
    {
      var names = cut.FindAll(".job-board-row .job-board-name").Select(e => e.TextContent.Trim()).ToList();
      Assert.Equal(["LinkedIn", "Хедхантер"], names.Order(StringComparer.OrdinalIgnoreCase));
    });
  }

  [Fact]
  public async Task Render_ShowsUrlAndDescription()
  {
    await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com", "Global network"));

    var cut = Context.Render<JobBoardsPage>();

    cut.WaitForAssertion(() =>
    {
      Assert.Contains("https://linkedin.com", cut.Markup);
      Assert.Contains("Global network", cut.Markup);
    });
  }

  [Fact]
  public async Task Render_ShowsFaviconFromBoardHost()
  {
    await Service.CreateAsync(Input("Head Hunter", "https://hh.ru"));

    var cut = Context.Render<JobBoardsPage>();

    cut.WaitForAssertion(() => Assert.Contains("https://hh.ru/favicon.ico", cut.Markup));
  }

  [Fact]
  public async Task Render_BoardWithFeed_ShowsFeedMarker()
  {
    await Service.CreateAsync(Input("Remote Game Jobs", "https://remotegamejobs.com", feedUrl: "https://remotegamejobs.com/rss"));
    await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com"));

    var cut = Context.Render<JobBoardsPage>();

    cut.WaitForElement(".job-board-row");
    cut.WaitForAssertion(() =>
    {
      var row = Assert.Single(cut.FindAll(".job-board-row"), r => r.QuerySelector(".job-board-feed") is not null);
      Assert.Equal("Remote Game Jobs", row.QuerySelector(".job-board-name")!.TextContent.Trim());
    });
  }

  [Fact]
  public async Task Render_BoardWithoutFeed_ShowsNoFeedMarker()
  {
    await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com"));

    var cut = Context.Render<JobBoardsPage>();

    cut.WaitForElement(".job-board-row");
    Assert.Empty(cut.FindAll(".job-board-feed"));
  }

  [Fact]
  public async Task Render_ShowsVacancyCountPerBoard()
  {
    var linkedIn = await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com"));
    await Service.CreateAsync(Input("Indeed", "https://indeed.com"));
    await PersistenceFixtures.AddVacancyWithJobBoardAsync(Database, SeedData.OwnerId, linkedIn.Id);
    await PersistenceFixtures.AddVacancyWithJobBoardAsync(Database, SeedData.OwnerId, linkedIn.Id);

    var cut = Context.Render<JobBoardsPage>();

    cut.WaitForAssertion(() =>
    {
      var counts = cut.FindAll(".job-board-row")
        .ToDictionary(
          r => r.QuerySelector(".job-board-name")!.TextContent.Trim(),
          r => r.QuerySelector(".job-board-vacancies")!.TextContent.Trim());
      Assert.Equal("2", counts["LinkedIn"]);
      Assert.Equal("0", counts["Indeed"]);
    });
  }

  [Fact]
  public void Render_NoBoards_ShowsNoRowsAndHasAddButton()
  {
    var cut = Context.Render<JobBoardsPage>();

    cut.WaitForElement(".job-board-add");
    Assert.Empty(cut.FindAll(".job-board-row"));
  }

  [Fact]
  public async Task TypeInSearch_FiltersBoards()
  {
    await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com"));
    await Service.CreateAsync(Input("Хедхантер", "https://hh.ru"));
    var cut = Context.Render<JobBoardsPage>();
    cut.WaitForAssertion(() => Assert.Contains("LinkedIn", cut.Markup));

    cut.Find(".job-board-search input").Input("хедх");

    cut.WaitForAssertion(() =>
    {
      Assert.Contains("Хедхантер", cut.Markup);
      Assert.DoesNotContain("LinkedIn", cut.Markup);
    }, TimeSpan.FromSeconds(5));
  }
}
