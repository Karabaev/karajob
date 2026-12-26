using Bunit;
using Karajob.Application.Catalogs;
using Karajob.Application.Companies;
using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Web.Components.Shared;
using Karajob.Web.Components.Catalogs;
using Karajob.Web.Components.Vacancies;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Vacancies;

public partial class VacancyPageTests : VacancyWebFixture
{
  [Fact]
  public async Task Render_ExistingVacancyWithMatch_ShowsMatchesSectionWithScoreAndRationale()
  {
    var trackId = await CreateTrackAsync("Unity RU");
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    await MutateAsync(created.Id, v => v.SetMatch(trackId, 73, "Solid fit", MatchAuthor.Ai));

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() =>
    {
      var section = cut.Find(".vacancy-matches");
      Assert.Contains("Unity RU", section.TextContent);
      Assert.Contains("73", section.QuerySelector(".vacancy-match-score")!.TextContent);
      Assert.Contains("Solid fit", section.QuerySelector(".vacancy-match-rationale")!.TextContent);
    });
  }

  [Fact]
  public async Task Render_ExistingVacancy_ShowsUrlAndStage()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal(created.Url, cut.Find(".vacancy-url input").GetAttribute("value")));
    Assert.False(string.IsNullOrWhiteSpace(cut.Find(".vacancy-stage").TextContent));
  }

  [Fact]
  public async Task Render_ExistingVacancyWithTitle_ShowsTitleInInlineDisplay()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", title: "Senior Unity Dev"));

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal("Senior Unity Dev", cut.Find(".vacancy-title .inline-text-display").TextContent.Trim()));
    Assert.Empty(cut.FindAll(".vacancy-title input"));
  }

  [Fact]
  public void Route_Page_IsOnlyTheVacancyIdRoute()
  {
    var templates = typeof(VacancyPage).GetCustomAttributes(typeof(RouteAttribute), false)
      .Cast<RouteAttribute>()
      .Select(r => r.Template)
      .ToList();

    Assert.Equal(["/vacancies/{Id:guid}"], templates);
  }

  [Fact]
  public async Task Render_Page_HasNoGeneralSaveButton()
  {
    var cut = await RenderVacancyPageAsync();

    Assert.Empty(cut.FindAll(".vacancy-save"));
  }

  [Fact]
  public async Task ClickDisplay_Title_ShowsFetchTitleButtonNextToInput()
  {
    var cut = await RenderVacancyPageAsync();
    Assert.Empty(cut.FindAll(".vacancy-fetch-title"));

    cut.Find(".vacancy-title .inline-text-display").Click();

    Assert.NotNull(cut.Find(".vacancy-title .vacancy-fetch-title"));
    Assert.NotNull(cut.Find(".vacancy-title .inline-text-input input"));
  }

  [Fact]
  public async Task ClickFetchTitle_ExistingVacancy_FillsTitleFromReader()
  {
    TitleReader.Title = "Fetched title";
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", title: "Old title"));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-title .inline-text-display").Click();
    TitleReader.RequestedUrls.Clear();

    cut.WaitForElement(".vacancy-fetch-title").Click();

    cut.WaitForAssertion(() => Assert.Equal("Fetched title", TitleText(cut)));
    Assert.Equal(["https://example.com/jobs/1"], TitleReader.RequestedUrls);
  }

  [Fact]
  public async Task Render_ExistingVacancy_ShowsOpenLinkToVacancyUrlInNewTab()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() =>
    {
      var link = cut.Find(".url-field-open");
      Assert.Equal(created.Url, link.GetAttribute("href"));
      Assert.Equal("_blank", link.GetAttribute("target"));
      Assert.Contains("noopener", link.GetAttribute("rel"));
    });
  }

  [Fact]
  public async Task Render_OpenLink_HasAccessibleLabel()
  {
    var cut = await RenderVacancyPageAsync();

    cut.WaitForAssertion(() => Assert.Equal("Open the link", cut.Find(".url-field-open").GetAttribute("aria-label")));
  }

  [Fact]
  public async Task Render_FetchTitleButton_HasAccessibleLabel()
  {
    var cut = await RenderVacancyPageAsync();
    cut.Find(".vacancy-title .inline-text-display").Click();

    cut.WaitForAssertion(() =>
      Assert.Equal("Fetch the title from the link", cut.Find(".vacancy-fetch-title").GetAttribute("aria-label")));
  }

  [Fact]
  public async Task Input_AnotherValidUrl_UpdatesOpenLinkHref()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".url-field-open");

    cut.Find(".vacancy-url input").Input("https://example.org/careers/7");

    cut.WaitForAssertion(() =>
      Assert.Equal("https://example.org/careers/7", cut.Find(".url-field-open").GetAttribute("href")));
  }

  [Theory]
  [InlineData("not a url")]
  [InlineData("javascript:alert(1)")]
  public async Task Input_NonHttpUrl_HidesOpenLink(string value)
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".url-field-open");

    cut.Find(".vacancy-url input").Input(value);

    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".url-field-open")));
  }

  [Fact]
  public async Task Input_Url_ShowsUrlFieldOpenLink()
  {
    Context.Render<MudPopoverProvider>();
    var cut = await RenderVacancyPageAsync();

    await UrlFieldProbe.TypeAsync(cut, ".vacancy-url", "https://example.com/jobs/42");

    UrlFieldProbe.AssertOpens(cut, ".vacancy-url", "https://example.com/jobs/42");
  }

  [Fact]
  public void Render_UnknownId_ShowsNotFoundHeading()
  {
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, Guid.NewGuid()));

    cut.WaitForAssertion(() => Assert.Contains("Vacancy not found", cut.Markup));
  }

  [Fact]
  public async Task Render_ExistingVacancy_ShowsDiscoveredItemAndTimelineWithDeleteOnlyForManualEvents()
  {
    var trackId = await CreateTrackAsync();
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", trackIds: [trackId]));
    await MutateAsync(created.Id, v => v.MoveTo(VacancyStage.Targeted, created.DiscoveredAt.AddHours(1)));
    await Vacancies.AddEventAsync(
      created.Id,
      new VacancyEventInput(ApplicationEventType.Note, created.DiscoveredAt.AddHours(2), "Позвонил рекрутер"));

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() =>
    {
      Assert.Contains("Позвонил рекрутер", cut.Find(".vacancy-timeline").TextContent);
      Assert.Contains("Discovered", cut.Find(".vacancy-timeline .timeline-discovered").TextContent);
      Assert.Single(cut.FindAll(".vacancy-timeline .timeline-delete"));
      Assert.True(cut.FindAll(".vacancy-timeline .timeline-item").Count >= 2);
      Assert.NotEmpty(cut.FindAll(".timeline-add"));
    });
  }

  [Fact]
  public async Task Render_ExistingVacancyWithSimilarOne_ShowsSimilarBlockWithLink()
  {
    var company = await Companies.CreateAsync(new CompanyInput("pixel-forge", "Pixel Forge", null, null, [], [], []));
    var first = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", company.Id, SeedData.UnityDeveloperRoleId));
    var second = await Vacancies.CreateAsync(Input("https://example.com/jobs/2", company.Id, SeedData.UnityDeveloperRoleId));

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, second.Id));

    cut.WaitForAssertion(() => Assert.Contains(
      cut.FindAll(".vacancy-similar a"),
      a => a.GetAttribute("href")!.TrimEnd('/').EndsWith($"/vacancies/{first.Id}", StringComparison.OrdinalIgnoreCase)));
  }

  [Fact]
  public async Task Render_ExistingVacancyWithoutSimilar_HasNoSimilarBlock()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForElement(".vacancy-url");
    Assert.Empty(cut.FindAll(".vacancy-similar"));
  }

  [Fact]
  public async Task Render_SimilarVacancyWithTitle_UsesTitleAsLinkText()
  {
    var cut = await RenderWithSimilarAsync("Senior Unity Dev");

    cut.WaitForAssertion(() => Assert.Equal("Senior Unity Dev", cut.Find(".vacancy-similar a").TextContent.Trim()));
  }

  [Fact]
  public async Task Render_SimilarVacancyWithoutTitle_UsesUrlAsLinkText()
  {
    var cut = await RenderWithSimilarAsync(null);

    cut.WaitForAssertion(() => Assert.Equal("https://example.com/jobs/1", cut.Find(".vacancy-similar a").TextContent.Trim()));
  }

  [Fact]
  public async Task Render_SimilarVacancy_CaptionContainsItsRoleName()
  {
    var cut = await RenderWithSimilarAsync("Senior Dev");

    cut.WaitForAssertion(() => Assert.Contains("Unity Developer", cut.Find(".vacancy-similar").TextContent));
  }

  private async Task<IRenderedComponent<VacancyPage>> RenderWithSimilarAsync(string? similarTitle)
  {
    var company = await Companies.CreateAsync(new CompanyInput("pixel-forge", "Pixel Forge", null, null, [], [], []));
    await Vacancies.CreateAsync(Input("https://example.com/jobs/1", company.Id, SeedData.UnityDeveloperRoleId, title: similarTitle));
    var current = await Vacancies.CreateAsync(Input("https://example.com/jobs/2", company.Id, SeedData.UnityDeveloperRoleId));

    return Context.Render<VacancyPage>(p => p.Add(c => c.Id, current.Id));
  }

  [Fact]
  public async Task Render_Page_ShowsPlatformsMultiSelectWithLabel()
  {
    var cut = await RenderVacancyPageAsync();

    cut.WaitForAssertion(() =>
    {
      var select = PlatformsSelect(cut).Instance;
      Assert.Equal("Platforms", select.Label);
    });
  }

  [Fact]
  public async Task Render_ExistingVacancy_ShowsStoredPlatforms()
  {
    var created = await Vacancies.CreateAsync(
      Input("https://example.com/jobs/1") with { PlatformIds = [SeedData.MobilePlatformId, SeedData.WebPlatformId] });

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal(
      new[] { SeedData.MobilePlatformId, SeedData.WebPlatformId }.Order(),
      PlatformsSelect(cut).Instance.Values.Order()));
  }

  [Fact]
  public async Task Select_PlatformsChanged_AutosavesReplacement()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { PlatformIds = [SeedData.PcPlatformId] });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Equal([SeedData.PcPlatformId], PlatformsSelect(cut).Instance.Values));

    await cut.InvokeAsync(() => PlatformsSelect(cut).Instance.ValuesChanged.InvokeAsync([SeedData.ConsolesPlatformId]));

    var found = await WaitForVacancyAsync(created.Id, v => v.PlatformIds.Contains(SeedData.ConsolesPlatformId));
    Assert.Equal([SeedData.ConsolesPlatformId], found.PlatformIds);
  }

  [Fact]
  public async Task Render_PageWithoutSalary_ShowsSalaryCurrencySelectWithCatalogCodesDefaultingToRub()
  {
    var cut = await RenderVacancyPageAsync();

    cut.WaitForAssertion(() =>
    {
      var select = SalaryCurrencySelect(cut);
      Assert.False(select.Instance.MultiSelection);
      Assert.Equal("RUB", select.Instance.Value);
      var codes = select.FindComponents<MudSelectItem<string>>().Select(i => i.Instance.Value).ToList();
      Assert.Equal(["EUR", "RUB", "USD"], codes.Order(StringComparer.Ordinal));
    });
  }

  [Fact]
  public async Task Render_CurrencyAddedToCatalog_IsListedInSalaryCurrencySelect()
  {
    await Catalogs.CreateAsync(CatalogKind.Currency, new CatalogInput("Фунт стерлингов", "GBP"));

    var cut = await RenderVacancyPageAsync();

    cut.WaitForAssertion(() => Assert.Contains(
      SalaryCurrencySelect(cut).FindComponents<MudSelectItem<string>>(),
      i => i.Instance.Value == "GBP"));
  }

  [Fact]
  public async Task Render_ExistingVacancyWithSalary_ShowsStoredCurrency()
  {
    var created = await Vacancies.CreateAsync(
      Input("https://example.com/jobs/1") with { SalaryMin = 3000, SalaryMax = 5000, SalaryCurrency = "EUR" });

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal("EUR", SalaryCurrencySelect(cut).Instance.Value));
  }

  [Fact]
  public async Task Change_SalaryMinWithDefaultCurrency_AutosavesRub()
  {
    var cut = await RenderVacancyPageAsync();

    await cut.InvokeAsync(() => SalaryMinField(cut).Instance.ValueChanged.InvokeAsync(3000L));

    var found = await WaitForVacancyAsync(RenderedVacancyId, v => v.SalaryMin is not null);
    Assert.Equal(3000, found.SalaryMin);
    Assert.Equal("RUB", found.SalaryCurrency);
  }

  [Fact]
  public async Task Change_SalaryCurrencyWithSalarySet_AutosavesChosenCode()
  {
    var created = await Vacancies.CreateAsync(
      Input("https://example.com/jobs/1") with { SalaryMin = 3000, SalaryCurrency = "RUB" });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Equal("RUB", SalaryCurrencySelect(cut).Instance.Value));

    await cut.InvokeAsync(() => SalaryCurrencySelect(cut).Instance.ValueChanged.InvokeAsync("USD"));

    var found = await WaitForVacancyAsync(created.Id, v => v.SalaryCurrency == "USD");
    Assert.Equal("USD", found.SalaryCurrency);
    Assert.Equal(3000, found.SalaryMin);
  }

  [Fact]
  public async Task Render_Page_ShowsEnginesMultiSelectWithLabel()
  {
    var cut = await RenderVacancyPageAsync();

    cut.WaitForAssertion(() =>
    {
      var select = EnginesSelect(cut).Instance;
      Assert.Equal("Engines", select.Label);
    });
  }

  [Fact]
  public async Task Render_ExistingVacancy_ShowsStoredEngines()
  {
    var created = await Vacancies.CreateAsync(
      Input("https://example.com/jobs/1") with { EngineIds = [SeedData.UnityEngineId, SeedData.GodotEngineId] });

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal(
      new[] { SeedData.UnityEngineId, SeedData.GodotEngineId }.Order(),
      EnginesSelect(cut).Instance.Values.Order()));
  }

  [Fact]
  public async Task Select_EnginesChanged_AutosavesReplacement()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { EngineIds = [SeedData.UnityEngineId] });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Equal([SeedData.UnityEngineId], EnginesSelect(cut).Instance.Values));

    await cut.InvokeAsync(() => EnginesSelect(cut).Instance.ValuesChanged.InvokeAsync([SeedData.CocosEngineId]));

    var found = await WaitForVacancyAsync(created.Id, v => v.EngineIds.Contains(SeedData.CocosEngineId));
    Assert.Equal([SeedData.CocosEngineId], found.EngineIds);
  }

  [Fact]
  public async Task Select_CompanyAndRoleMatchingExistingVacancy_ShowsSimilarBlock()
  {
    var company = await Companies.CreateAsync(new CompanyInput("pixel-forge", "Pixel Forge", null, null, [], [], []));
    await Vacancies.CreateAsync(Input("https://example.com/jobs/1", company.Id, SeedData.UnityDeveloperRoleId));
    var cut = await RenderVacancyPageAsync(Input("https://example.com/jobs/2"));

    await SelectCompanyAsync(cut, ToItem(company));
    Assert.Empty(cut.FindAll(".vacancy-similar"));
    await SelectRoleAsync(cut, SeedData.UnityDeveloperRoleId);

    cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".vacancy-similar")));
  }

  [Fact]
  public async Task AddEvent_NoteFromTimelineDialog_AppearsInTimeline()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    Context.Render<MudPopoverProvider>();
    var provider = Context.Render<MudDialogProvider>();
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".timeline-add").Click();
    provider.WaitForElement(".event-note textarea, .event-note input").Input("Позвонил рекрутер");

    provider.Find(".event-save").Click();

    cut.WaitForAssertion(() => Assert.Contains(
      cut.FindAll(".vacancy-timeline .timeline-item"),
      item => item.TextContent.Contains("Позвонил рекрутер")));
  }

  [Fact]
  public async Task Select_CreateEntryAndCancelDialog_KeepsPreviousCompany()
  {
    var company = await Companies.CreateAsync(new CompanyInput("pixel-forge", "Pixel Forge", null, null, [], [], []));
    await Vacancies.CreateAsync(Input("https://example.com/jobs/1", company.Id, SeedData.UnityDeveloperRoleId));
    Context.Render<MudPopoverProvider>();
    var provider = Context.Render<MudDialogProvider>();
    var cut = await RenderVacancyPageAsync(Input("https://example.com/jobs/2"));
    await SelectCompanyAsync(cut, ToItem(company));
    await SelectRoleAsync(cut, SeedData.UnityDeveloperRoleId);
    cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".vacancy-similar")));

    var pending = cut.InvokeAsync(() => CompanyAutocomplete(cut).Instance.ValueChanged.InvokeAsync(
      new CompanyListItem(Guid.Empty, "", "+ Create \"Other\"", null, [], false, [])));
    provider.WaitForElement(".company-name");
    provider.FindAll("button").First(b => b.TextContent.Contains("Cancel")).Click();
    await pending.WaitAsync(TimeSpan.FromSeconds(5));

    cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".vacancy-similar")));
    var found = await WaitForVacancyAsync(RenderedVacancyId, v => v.CompanyId == company.Id);
    Assert.Equal("Pixel Forge", found.CompanyName);
  }

  [Fact]
  public async Task CreateCompany_Submitted_ShowsSnackbarWithLinkToCompanyPage()
  {
    Context.Render<MudPopoverProvider>();
    var snackbars = Context.Render<MudSnackbarProvider>();
    var provider = Context.Render<MudDialogProvider>();
    var cut = await RenderVacancyPageAsync();
    cut.WaitForElement(".vacancy-url");

    var pending = cut.InvokeAsync(() => CompanyAutocomplete(cut).Instance.ValueChanged.InvokeAsync(
      new CompanyListItem(Guid.Empty, "", "+ Create \"Other\"", null, [], false, [])));
    provider.WaitForElement(".company-name input").Input("Other Co");
    provider.WaitForElement(".company-slug input").Input("other-co");
    provider.Find(".company-save").Click();
    await pending.WaitAsync(TimeSpan.FromSeconds(5));

    var snackbar = Assert.Single(Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
    Assert.Equal(Severity.Success, snackbar.Severity);
    snackbars.WaitForAssertion(() =>
    {
      Assert.Contains("Company “Other Co” created", snackbars.Markup);
      Assert.Single(snackbars.FindAll("a[href='/companies/other-co']"));
    });
    var link = snackbars.Find("a[href='/companies/other-co']");
    Assert.Equal("_blank", link.GetAttribute("target"));
    Assert.Contains("noopener", link.GetAttribute("rel"));
    Assert.Equal("Open company page", link.TextContent.Trim());
  }

  [Fact]
  public async Task CreateCompany_DialogCanceled_ShowsNoSnackbar()
  {
    Context.Render<MudPopoverProvider>();
    var provider = Context.Render<MudDialogProvider>();
    var cut = await RenderVacancyPageAsync();
    cut.WaitForElement(".vacancy-url");

    var pending = cut.InvokeAsync(() => CompanyAutocomplete(cut).Instance.ValueChanged.InvokeAsync(
      new CompanyListItem(Guid.Empty, "", "+ Create \"Other\"", null, [], false, [])));
    provider.WaitForElement(".company-name");
    provider.FindAll("button").First(b => b.TextContent.Contains("Cancel")).Click();
    await pending.WaitAsync(TimeSpan.FromSeconds(5));

    Assert.Empty(Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
  }

  private async Task<Guid> CreateWithLetterAsync(VacancyStage stage, string? letter, ApplicationOutcome outcome = ApplicationOutcome.Rejected)
  {
    var trackId = await CreateTrackAsync();
    if (stage == VacancyStage.Inbox)
    {
      return (await Vacancies.CreateAsync(Input("https://example.com/jobs/letter", trackIds: [trackId]))).Id;
    }

    return await CreateOnBoardAsync(stage, trackId, "https://example.com/jobs/letter", outcome, letter);
  }

  [Fact]
  public async Task Render_ClosedVacancy_ShowsReopenButton()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Closed, trackId, "https://example.com/jobs/1");

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));

    cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".vacancy-reopen")));
  }

  [Theory]
  [InlineData(VacancyStage.Inbox)]
  [InlineData(VacancyStage.Targeted)]
  [InlineData(VacancyStage.Applied)]
  [InlineData(VacancyStage.Interviewing)]
  public async Task Render_VacancyNotClosed_HasNoReopenButton(VacancyStage stage)
  {
    var trackId = await CreateTrackAsync();
    var id = stage == VacancyStage.Inbox
      ? (await Vacancies.CreateAsync(Input("https://example.com/jobs/1"))).Id
      : await CreateOnBoardAsync(stage, trackId, "https://example.com/jobs/1");

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));

    cut.WaitForElement(".vacancy-stage");
    Assert.Empty(cut.FindAll(".vacancy-reopen"));
  }

  [Fact]
  public async Task Reopen_ViaDialog_ReloadsPageWithNewStage()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Closed, trackId, "https://example.com/jobs/1");
    Context.Render<MudPopoverProvider>();
    var provider = Context.Render<MudDialogProvider>();
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));
    var closedLabel = cut.WaitForElement(".vacancy-stage").TextContent;
    cut.WaitForElement(".vacancy-reopen").Click();

    provider.WaitForElement(".reopen-submit").Click();

    cut.WaitForAssertion(() =>
    {
      Assert.NotEqual(closedLabel, cut.Find(".vacancy-stage").TextContent);
      Assert.Empty(cut.FindAll(".vacancy-reopen"));
    });
    Assert.NotEqual(VacancyStage.Closed, (await Vacancies.FindAsync(id))!.Stage);
  }

  private static CompanyListItem ToItem(CompanyDetails company)
  {
    return new CompanyListItem(company.Id, company.Slug, company.Name, company.IconUrl, company.Domains, company.IsBlacklisted, []);
  }

  private static IRenderedComponent<MudAutocomplete<CompanyListItem>> CompanyAutocomplete(IRenderedComponent<VacancyPage> cut)
  {
    return cut.FindComponent<MudAutocomplete<CompanyListItem>>();
  }

  private static async Task SelectCompanyAsync(IRenderedComponent<VacancyPage> cut, CompanyListItem company)
  {
    await cut.InvokeAsync(() => CompanyAutocomplete(cut).Instance.ValueChanged.InvokeAsync(company));
  }

  [Fact]
  public async Task Render_RoleSelected_TracksSelectOffersOnlyTracksOfThatRole()
  {
    var unity = await CreateTrackAsync("Unity one");
    await CreateTrackAsync("Unreal one", SeedData.UnrealDeveloperRoleId);
    var cut = await RenderVacancyPageAsync();
    cut.WaitForElement(".vacancy-url input");

    await SelectRoleAsync(cut, SeedData.UnityDeveloperRoleId);

    cut.WaitForAssertion(() => Assert.Equal([unity], TrackOptionIds(cut)));
  }

  [Fact]
  public async Task Render_RoleSelected_TracksSelectOffersTracksWithThatAdditionalRole()
  {
    var unity = await CreateTrackAsync("Unity one");
    var both = await CreateTrackAsync("Unreal and Unity", SeedData.UnrealDeveloperRoleId, additionalRoleIds: [SeedData.UnityDeveloperRoleId]);
    await CreateTrackAsync("Unreal one", SeedData.UnrealDeveloperRoleId);
    var cut = await RenderVacancyPageAsync();
    cut.WaitForElement(".vacancy-url input");

    await SelectRoleAsync(cut, SeedData.UnityDeveloperRoleId);

    cut.WaitForAssertion(() => Assert.Equal(new[] { unity, both }.Order(), TrackOptionIds(cut).Order()));
  }

  [Fact]
  public async Task Render_NoRoleSelected_TracksSelectOffersAllTracks()
  {
    var unity = await CreateTrackAsync("Unity one");
    var unreal = await CreateTrackAsync("Unreal one", SeedData.UnrealDeveloperRoleId);

    var cut = await RenderVacancyPageAsync();

    cut.WaitForAssertion(() => Assert.Equal(new[] { unity, unreal }.Order(), TrackOptionIds(cut).Order()));
  }

  [Fact]
  public async Task Render_SelectedTrackOfAnotherRole_StaysInOptions()
  {
    var unity = await CreateTrackAsync("Unity one");
    var unreal = await CreateTrackAsync("Unreal one", SeedData.UnrealDeveloperRoleId);
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", roleId: SeedData.UnityDeveloperRoleId, trackIds: [unity]));
    await MutateAsync(created.Id, v => v.RoleId = SeedData.UnrealDeveloperRoleId);

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal(new[] { unity, unreal }.Order(), TrackOptionIds(cut).Order()));
  }

  [Fact]
  public async Task Render_RoleChangedAfterTrackSelected_KeepsSelectedTrackAndHidesOthersOfOtherRoles()
  {
    var unity = await CreateTrackAsync("Unity one");
    var unityTwo = await CreateTrackAsync("Unity two");
    await CreateTrackAsync("Unreal one", SeedData.UnrealDeveloperRoleId);
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", roleId: SeedData.UnityDeveloperRoleId, trackIds: [unity]));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-url input");

    await SelectRoleAsync(cut, SeedData.UnrealDeveloperRoleId);

    cut.WaitForAssertion(() => Assert.DoesNotContain(unityTwo, TrackOptionIds(cut)));
    Assert.Contains(unity, TrackOptionIds(cut));
  }

  [Fact]
  public async Task Render_TrackOption_ShowsNameAndSummary()
  {
    await CreateDetailedTrackAsync();
    var popover = Context.Render<MudPopoverProvider>();
    var cut = await RenderVacancyPageAsync();
    cut.WaitForElement(".vacancy-tracks");
    var select = cut.FindComponents<MudSelect<Guid>>().Single(c => c.Instance.Class?.Contains("vacancy-tracks") == true);

    select.Find(".mud-input-control").MouseDown();

    popover.WaitForAssertion(() =>
    {
      var item = Assert.Single(popover.FindAll(".mud-list-item"), i => i.TextContent.Contains("Detailed one"));
      Assert.Contains("EN · Mobile, PC · Hybrid", item.TextContent);
    });
  }

  [Fact]
  public async Task Render_TrackSelected_ClosedFieldShowsNameOnly()
  {
    var trackId = await CreateDetailedTrackAsync();
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", trackIds: [trackId]));

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() =>
    {
      var select = cut.FindComponents<MudSelect<Guid>>().Single(c => c.Instance.Class?.Contains("vacancy-tracks") == true);
      var fieldText = select.Find("input").GetAttribute("value");
      Assert.Equal("Detailed one", fieldText);
      Assert.DoesNotContain("EN ·", fieldText);
    });
  }

  private async Task<Guid> CreateDetailedTrackAsync()
  {
    return await CreateTrackAsync(
      "Detailed one",
      platformIds: [SeedData.PcPlatformId, SeedData.MobilePlatformId],
      workFormat: WorkFormat.Hybrid,
      languageId: SeedData.EnglishLanguageId);
  }

  private static List<Guid> TrackOptionIds(IRenderedComponent<VacancyPage> cut)
  {
    var select = cut.FindComponents<MudSelect<Guid>>().Single(c => c.Instance.Class?.Contains("vacancy-tracks") == true);
    return select.FindComponents<MudSelectItem<Guid>>().Select(i => i.Instance.Value).ToList();
  }

  private static IRenderedComponent<CatalogMultiAutocomplete> PlatformsSelect(IRenderedComponent<VacancyPage> cut)
  {
    return cut.FindComponents<CatalogMultiAutocomplete>().Single(c => c.Instance.Class?.Contains("vacancy-platforms") == true);
  }

  private static IRenderedComponent<CatalogMultiAutocomplete> EnginesSelect(IRenderedComponent<VacancyPage> cut)
  {
    return cut.FindComponents<CatalogMultiAutocomplete>().Single(c => c.Instance.Class?.Contains("vacancy-engines") == true);
  }

  private static IRenderedComponent<MudSelect<string>> SalaryCurrencySelect(IRenderedComponent<VacancyPage> cut)
  {
    return cut.FindComponents<MudSelect<string>>().Single(c => c.Instance.Class?.Contains("vacancy-salary-currency") == true);
  }

  private static IRenderedComponent<MudNumericField<long?>> SalaryMinField(IRenderedComponent<VacancyPage> cut)
  {
    return cut.FindComponents<MudNumericField<long?>>().Single(c => c.Instance.Class?.Contains("vacancy-salary-min") == true);
  }

  private static async Task SelectRoleAsync(IRenderedComponent<VacancyPage> cut, Guid roleId)
  {
    var select = cut.FindComponents<MudSelect<Guid?>>().Single(c => c.Instance.Class!.Contains("vacancy-role"));
    await cut.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync(roleId));
  }

  [Fact]
  public async Task Render_VacancyWithMarkdownDescription_ShowsRenderedPreview()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { Description = "## Duties\n\n- one\n- two" });

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() =>
    {
      var preview = cut.Find(".vacancy-description .markdown-field-preview");
      Assert.NotNull(preview.QuerySelector("h2"));
      Assert.Equal(2, preview.QuerySelectorAll("li").Length);
    });
  }

  [Fact]
  public async Task Render_VacancyWithDescription_ShowsRawMarkdownInTextarea()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { Description = "## Duties" });

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Contains("## Duties", cut.Find(".vacancy-description textarea").TextContent));
  }

  [Fact]
  public async Task Navigate_ToAnotherVacancy_ResetsDescriptionToCollapsedPreviewWithoutUnsavedDraft()
  {
    var first = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { Description = "first" });
    var second = await Vacancies.CreateAsync(Input("https://example.com/jobs/2") with { Description = "second" });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, first.Id));
    cut.WaitForElement(".vacancy-description textarea").Input("unsaved draft");
    cut.Find(".vacancy-description .markdown-field-expand").Click();

    cut.Render(p => p.Add(c => c.Id, second.Id));

    cut.WaitForAssertion(() =>
    {
      Assert.Contains("second", cut.Find(".vacancy-description textarea").TextContent);
      Assert.Empty(cut.FindAll(".vacancy-description .commit-field-toolbar"));
      Assert.DoesNotContain("markdown-field-expanded", cut.Find(".vacancy-description").ClassList);
    });
  }

  private async Task<VacancyDetails> WaitForVacancyAsync(Guid id, Func<VacancyDetails, bool> done)
  {
    var deadline = DateTime.UtcNow.AddSeconds(5);
    var found = await Vacancies.FindAsync(id);
    while (DateTime.UtcNow < deadline && !done(found!))
    {
      await Task.Delay(50);
      found = await Vacancies.FindAsync(id);
    }

    return found!;
  }

  private static string? TitleText(IRenderedComponent<VacancyPage> cut)
  {
    return cut.FindAll(".vacancy-title .inline-text-display").FirstOrDefault()?.TextContent.Trim()
      ?? cut.FindAll(".vacancy-title .inline-text-input input").FirstOrDefault()?.GetAttribute("value");
  }
}
