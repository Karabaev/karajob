using Bunit;
using Karajob.Application.Persistence;
using Karajob.Application.Scanning;
using Karajob.Application.Users;
using Karajob.Domain.Scanning;
using Karajob.Infrastructure.Persistence;
using Karajob.Infrastructure.Users;
using Karajob.Tests.Application;
using Karajob.Tests.Infrastructure.Persistence;
using Karajob.Web.Components.Common;
using Karajob.Web.Components.Pages;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Karajob.Tests.Web.Components.Pages;

public class ScansPageTests : IAsyncLifetime
{
  private static readonly DateTime Now = new(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);

  private readonly BunitContext context = new();
  private readonly FakeScanExecutor executor = new();
  private SqliteTestDatabase database = null!;

  public async Task InitializeAsync()
  {
    database = await SqliteTestDatabase.CreateAsync();
    var factory = new TestDbContextFactory(database, SeedData.OwnerId);
    context.Services.AddSingleton<IKarajobDbContextFactory>(factory);
    context.Services.AddSingleton<ICurrentUser>(new FixedCurrentUser(SeedData.OwnerId));
    context.Services.AddSingleton(TimeProvider.System);
    context.Services.AddScoped<UserDates>();
    context.Services.AddSingleton(new ScanLogService(factory));
    context.Services.AddSingleton(new ScanCoordinator(executor));
  }

  // MudBlazor services are IAsyncDisposable only, and xUnit v2 disposes test classes synchronously.
  public async Task DisposeAsync()
  {
    await context.DisposeAsync();
    await database.DisposeAsync();
  }

  [Fact]
  public async Task Render_LatestRunSkippedTracks_ShowsAlertWithEveryName()
  {
    await SeedRunAsync(Now, "Unity EU", "Backend");

    var cut = RenderPage();

    var alert = cut.WaitForElement(".scan-skipped-alert").TextContent;
    Assert.Contains("Unity EU", alert);
    Assert.Contains("Backend", alert);
  }

  [Fact]
  public async Task Render_RunWithSkippedTracks_ShowsCountChipInItsRow()
  {
    await SeedRunAsync(Now, "Unity EU", "Backend");

    var cut = RenderPage();

    var row = cut.WaitForElement(".scan-row");
    var chip = Assert.Single(row.QuerySelectorAll(".scan-skipped"));
    Assert.Equal("2", chip.TextContent.Trim());
  }

  [Fact]
  public async Task Render_CleanRun_HasNoAlertAndNoChip()
  {
    await SeedRunAsync(Now);

    var cut = RenderPage();

    cut.WaitForElement(".scan-row");
    Assert.Empty(cut.FindAll(".scan-skipped-alert"));
    Assert.Empty(cut.FindAll(".scan-skipped"));
  }

  [Fact]
  public async Task Render_OnlyOlderRunSkippedTracks_ShowsChipInItsRowButNoAlert()
  {
    await SeedRunAsync(Now, "Unity EU");
    await SeedRunAsync(Now.AddHours(1));

    var cut = RenderPage();

    cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".scan-row").Count));
    var rows = cut.FindAll(".scan-row");
    Assert.Empty(rows[0].QuerySelectorAll(".scan-skipped"));
    Assert.Equal("1", Assert.Single(rows[1].QuerySelectorAll(".scan-skipped")).TextContent.Trim());
    Assert.Empty(cut.FindAll(".scan-skipped-alert"));
  }

  [Fact]
  public async Task ScanNow_RunSkipsTrack_ShowsAlert()
  {
    await SeedRunAsync(Now);
    executor.OnExecute = () => SeedRunAsync(Now.AddHours(1), "Unity EU");
    var cut = RenderPage();
    cut.WaitForElement(".scan-row");

    cut.Find(".scan-now").Click();

    cut.WaitForAssertion(() => Assert.Contains("Unity EU", cut.Find(".scan-skipped-alert").TextContent));
  }

  private IRenderedComponent<Scans> RenderPage()
  {
    context.Render<MudPopoverProvider>();
    return context.Render<Scans>();
  }

  private async Task SeedRunAsync(DateTime startedAt, params string[] skippedTracks)
  {
    await using var db = database.CreateContext(SeedData.OwnerId);
    var run = new ScanRun(SeedData.OwnerId, ScanTrigger.Scheduled, startedAt, startedAt.AddMinutes(1), 1, 1, 0);
    run.SkippedTracks.AddRange(skippedTracks);
    db.ScanRuns.Add(run);
    await db.SaveChangesAsync();
  }

  private class FakeScanExecutor : IScanExecutor
  {
    public Func<Task> OnExecute { get; set; } = () => Task.CompletedTask;

    public Task ExecuteAsync(ScanTrigger trigger, CancellationToken cancellationToken = default)
    {
      return OnExecute();
    }
  }

  public ScansPageTests()
  {
    context.JSInterop.Mode = JSRuntimeMode.Loose;
    context.Services.AddMudServices();
    context.Services.AddLocalization();
  }
}
