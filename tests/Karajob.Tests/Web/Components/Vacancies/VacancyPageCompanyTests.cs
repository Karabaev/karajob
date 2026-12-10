using Bunit;
using Karajob.Application.Companies;
using Karajob.Web.Components.Vacancies;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Vacancies;

public class VacancyPageCompanyTests : VacancyWebFixture
{
  private const string IconUrl = "https://pixel-forge.example/favicon.ico";

  [Fact]
  public async Task Render_VacancyWithCompany_ShowsOpenCompanyLinkInNewTab()
  {
    var id = await CreateWithCompanyAsync(await CreatePixelForgeAsync());

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));

    cut.WaitForAssertion(() =>
    {
      var link = cut.Find(".vacancy-open-company");
      Assert.Equal("/companies/pixel-forge", link.GetAttribute("href"));
      Assert.Equal("_blank", link.GetAttribute("target"));
      Assert.Contains("noopener", link.GetAttribute("rel"));
    });
  }

  [Fact]
  public async Task Render_OpenCompanyLink_HasAccessibleLabel()
  {
    var id = await CreateWithCompanyAsync(await CreatePixelForgeAsync());

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));

    cut.WaitForAssertion(() =>
      Assert.Equal("Open company page", cut.Find(".vacancy-open-company").GetAttribute("aria-label")));
  }

  [Fact]
  public async Task Render_VacancyWithoutCompany_HasNoOpenCompanyLinkAndNoFieldIcon()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForElement(".vacancy-url");
    Assert.Empty(cut.FindAll(".vacancy-open-company"));
    Assert.Empty(cut.FindAll(".company-field .company-icon"));
  }

  [Fact]
  public void Render_NewVacancy_HasNoOpenCompanyLinkAndNoFieldIcon()
  {
    var cut = Context.Render<VacancyPage>();

    cut.WaitForElement(".vacancy-url");
    Assert.Empty(cut.FindAll(".vacancy-open-company"));
    Assert.Empty(cut.FindAll(".company-field .company-icon"));
  }

  [Fact]
  public async Task Render_VacancyWithCompany_ShowsCompanyIconNextToField()
  {
    var id = await CreateWithCompanyAsync(await CreatePixelForgeAsync());

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));

    cut.WaitForAssertion(() =>
    {
      var field = cut.Find(".company-field");
      Assert.NotNull(field.QuerySelector("input"));
      Assert.Equal(IconUrl, field.QuerySelector(".company-icon img")?.GetAttribute("src"));
    });
  }

  [Fact]
  public async Task Render_CompanyWithoutIconUrl_ShowsLetterIconNextToField()
  {
    var company = await Companies.CreateAsync(new CompanyInput("pixel-forge", "Pixel Forge", null, null, [], [], []));
    var id = await CreateWithCompanyAsync(company);

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));

    cut.WaitForAssertion(() =>
    {
      var icon = cut.Find(".company-field .company-icon");
      Assert.Equal("P", icon.TextContent.Trim());
      Assert.Null(icon.QuerySelector("img"));
    });
  }

  [Fact]
  public async Task Select_CompanyFromSearchOnNewPage_ShowsOpenCompanyLinkAndIcon()
  {
    await CreatePixelForgeAsync();
    var cut = Context.Render<VacancyPage>();
    cut.WaitForElement(".vacancy-url");

    await PickFromSearchAsync(cut, "Pixel Forge");

    cut.WaitForAssertion(() =>
    {
      Assert.Equal("/companies/pixel-forge", cut.Find(".vacancy-open-company").GetAttribute("href"));
      Assert.Equal(IconUrl, cut.Find(".company-field .company-icon img").GetAttribute("src"));
    });
  }

  [Fact]
  public async Task Select_AnotherCompany_OpenCompanyLinkAndIconFollowSelection()
  {
    var id = await CreateWithCompanyAsync(await CreatePixelForgeAsync());
    await Companies.CreateAsync(new CompanyInput("acme", "Acme Corp", "https://acme.example", null, [], [], []));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));
    cut.WaitForElement(".vacancy-url");

    await PickFromSearchAsync(cut, "Acme Corp");

    cut.WaitForAssertion(() =>
    {
      Assert.Equal("/companies/acme", cut.Find(".vacancy-open-company").GetAttribute("href"));
      Assert.Equal("https://acme.example/favicon.ico", cut.Find(".company-field .company-icon img").GetAttribute("src"));
    });
  }

  [Fact]
  public async Task Clear_CompanyField_HidesOpenCompanyLinkAndIcon()
  {
    await CreatePixelForgeAsync();
    var cut = Context.Render<VacancyPage>();
    cut.WaitForElement(".vacancy-url");
    await PickFromSearchAsync(cut, "Pixel Forge");
    cut.WaitForElement(".vacancy-open-company");

    await cut.InvokeAsync(() => CompanyAutocomplete(cut).Instance.ValueChanged.InvokeAsync(null));

    cut.WaitForAssertion(() =>
    {
      Assert.Empty(cut.FindAll(".vacancy-open-company"));
      Assert.Empty(cut.FindAll(".company-field .company-icon"));
    });
  }

  [Fact]
  public async Task CreateCompany_FromField_ShowsOpenCompanyLinkAndIconForCreatedCompany()
  {
    Context.Render<MudPopoverProvider>();
    var provider = Context.Render<MudDialogProvider>();
    var cut = Context.Render<VacancyPage>();
    cut.WaitForElement(".vacancy-url");

    var pending = cut.InvokeAsync(() => CompanyAutocomplete(cut).Instance.ValueChanged.InvokeAsync(
      new CompanyListItem(Guid.Empty, "", "+ Create \"Other\"", null, [], false, [])));
    provider.WaitForElement(".company-name input").Input("Other Co");
    provider.WaitForElement(".company-slug input").Input("other-co");
    provider.Find(".company-domain input").Change("other.example");
    provider.Find(".company-save").Click();
    await pending.WaitAsync(TimeSpan.FromSeconds(5));

    cut.WaitForAssertion(() =>
    {
      Assert.Equal("/companies/other-co", cut.Find(".vacancy-open-company").GetAttribute("href"));
      Assert.Equal("https://other.example/favicon.ico", cut.Find(".company-field .company-icon img").GetAttribute("src"));
    });
  }

  [Fact]
  public async Task Save_ExistingVacancyWithCompany_KeepsOpenCompanyLinkAndIcon()
  {
    var id = await CreateWithCompanyAsync(await CreatePixelForgeAsync());
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));
    cut.WaitForElement(".vacancy-title input").Change("New title");

    cut.Find(".vacancy-save").Click();

    var deadline = DateTime.UtcNow.AddSeconds(5);
    var found = await Vacancies.FindAsync(id);
    while (DateTime.UtcNow < deadline && found!.Title != "New title")
    {
      await Task.Delay(50);
      found = await Vacancies.FindAsync(id);
    }

    Assert.Equal("New title", found!.Title);
    cut.WaitForAssertion(() =>
    {
      Assert.Equal("/companies/pixel-forge", cut.Find(".vacancy-open-company").GetAttribute("href"));
      Assert.Equal(IconUrl, cut.Find(".company-field .company-icon img").GetAttribute("src"));
    });
  }

  [Fact]
  public async Task Search_CompanyDropdown_ShowsCompanyLabelWithIconForEachCompany()
  {
    await CreatePixelForgeAsync();
    await Companies.CreateAsync(new CompanyInput("pixel-art", "Pixel Art", null, null, [], [], []));
    var popovers = Context.Render<MudPopoverProvider>();
    var cut = Context.Render<VacancyPage>();
    cut.WaitForElement(".vacancy-url");

    CompanyAutocomplete(cut).Find("input").Input("Pixel");

    popovers.WaitForAssertion(
      () =>
      {
        var forge = Assert.Single(popovers.FindAll(".mud-list-item"), i => i.TextContent.Contains("Pixel Forge"));
        Assert.Equal(IconUrl, forge.QuerySelector(".company-label .company-icon img")?.GetAttribute("src"));
        var art = Assert.Single(popovers.FindAll(".mud-list-item"), i => i.TextContent.Contains("Pixel Art"));
        Assert.NotNull(art.QuerySelector(".company-label .company-icon"));
        Assert.Null(art.QuerySelector(".company-icon img"));
      },
      TimeSpan.FromSeconds(5));
  }

  [Fact]
  public async Task Search_CompanyDropdownCreateEntry_HasNoCompanyIcon()
  {
    await CreatePixelForgeAsync();
    var popovers = Context.Render<MudPopoverProvider>();
    var cut = Context.Render<VacancyPage>();
    cut.WaitForElement(".vacancy-url");

    CompanyAutocomplete(cut).Find("input").Input("Pix");

    popovers.WaitForAssertion(
      () =>
      {
        var create = Assert.Single(popovers.FindAll(".mud-list-item"), i => i.TextContent.Contains("+ Create \"Pix\""));
        Assert.Null(create.QuerySelector(".company-icon"));
      },
      TimeSpan.FromSeconds(5));
  }

  private Task<CompanyDetails> CreatePixelForgeAsync()
  {
    return Companies.CreateAsync(
      new CompanyInput("pixel-forge", "Pixel Forge", "https://pixel-forge.example", null, [], [], []));
  }

  private async Task<Guid> CreateWithCompanyAsync(CompanyDetails company)
  {
    return (await Vacancies.CreateAsync(Input("https://example.com/jobs/1", company.Id))).Id;
  }

  private static IRenderedComponent<MudAutocomplete<CompanyListItem>> CompanyAutocomplete(IRenderedComponent<VacancyPage> cut)
  {
    return cut.FindComponent<MudAutocomplete<CompanyListItem>>();
  }

  private static async Task PickFromSearchAsync(IRenderedComponent<VacancyPage> cut, string name)
  {
    await cut.InvokeAsync(async () =>
    {
      var autocomplete = CompanyAutocomplete(cut).Instance;
      var found = await autocomplete.SearchFunc!(name, CancellationToken.None)!;
      await autocomplete.ValueChanged.InvokeAsync(found!.Single(c => c.Name == name));
    });
  }
}
