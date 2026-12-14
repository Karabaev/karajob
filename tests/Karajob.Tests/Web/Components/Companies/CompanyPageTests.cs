using Bunit;
using Karajob.Application.Companies;
using Karajob.Domain.Companies;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Web.Components.Shared;
using Karajob.Web.Components.Companies;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Companies;

public class CompanyPageTests : CompanyWebFixture
{
  [Fact]
  public void TypeName_OnNewPage_FillsSlugWithSlugifiedName()
  {
    var cut = Context.Render<CompanyPage>();

    cut.Find(".company-name input").Input("Pixel Forge");

    cut.WaitForAssertion(() => Assert.Equal("pixel-forge", cut.Find(".company-slug input").GetAttribute("value")));
  }

  [Fact]
  public async Task Save_SlugTakenByAnotherCompany_ShowsConflictMessageWithOtherName()
  {
    await Service.CreateAsync(Input("pixel-forge", "Taken Studio"));
    var cut = Context.Render<CompanyPage>();
    cut.Find(".company-name input").Input("Pixel Forge");
    cut.WaitForAssertion(() => Assert.Equal("pixel-forge", cut.Find(".company-slug input").GetAttribute("value")));

    cut.Find(".company-save").Click();

    cut.WaitForAssertion(() => Assert.Contains("Taken Studio", cut.Markup));
  }

  [Fact]
  public async Task Save_ValidNewCompany_PersistsCompany()
  {
    var cut = Context.Render<CompanyPage>();
    cut.Find(".company-name input").Input("Pixel Forge");
    cut.WaitForAssertion(() => Assert.Equal("pixel-forge", cut.Find(".company-slug input").GetAttribute("value")));

    cut.Find(".company-save").Click();

    await WaitForCompanyAsync("pixel-forge");
  }

  [Fact]
  public async Task Render_ExistingCompany_ShowsNameInNameInput()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge"));

    var cut = Context.Render<CompanyPage>(p => p.Add(c => c.Slug, "pixel-forge"));

    cut.WaitForAssertion(() => Assert.Equal("Pixel Forge", cut.Find(".company-name input").GetAttribute("value")));
  }

  [Fact]
  public async Task Render_ExistingCompany_ListsProjectsByName()
  {
    var company = await Service.CreateAsync(Input("pixel-forge", "Pixel Forge"));
    await Service.AddProjectAsync(company.Id, new ProjectInput("Dragon Quest", null, null, ProjectStatus.InDevelopment, null));
    await Service.AddProjectAsync(company.Id, new ProjectInput("Star Raiders", null, null, ProjectStatus.Released, null));

    var cut = Context.Render<CompanyPage>(p => p.Add(c => c.Slug, "pixel-forge"));

    cut.WaitForAssertion(() =>
    {
      Assert.Contains("Dragon Quest", cut.Markup);
      Assert.Contains("Star Raiders", cut.Markup);
    });
  }

  [Fact]
  public async Task Render_ProjectWithEngine_ShowsEngineNameInSubtitle()
  {
    var company = await Service.CreateAsync(Input("pixel-forge", "Pixel Forge"));
    await Service.AddProjectAsync(company.Id, new ProjectInput("Dragon Quest", "RPG", SeedData.UnityEngineId, ProjectStatus.InDevelopment, null));

    var cut = Context.Render<CompanyPage>(p => p.Add(c => c.Slug, "pixel-forge"));

    cut.WaitForAssertion(() =>
    {
      Assert.Contains("RPG · Unity · In development", cut.Markup);
    });
  }

  [Fact]
  public async Task Render_ProjectWithoutEngine_ShowsSubtitleWithoutEngine()
  {
    var company = await Service.CreateAsync(Input("pixel-forge", "Pixel Forge"));
    await Service.AddProjectAsync(company.Id, new ProjectInput("Dragon Quest", "RPG", null, ProjectStatus.InDevelopment, null));

    var cut = Context.Render<CompanyPage>(p => p.Add(c => c.Slug, "pixel-forge"));

    cut.WaitForAssertion(() => Assert.Contains("RPG · In development", cut.Markup));
  }

  [Fact]
  public async Task SaveCompany_ExistingCompany_KeepsUnsavedNote()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge"));
    var cut = Context.Render<CompanyPage>(p => p.Add(c => c.Slug, "pixel-forge"));
    cut.WaitForAssertion(() => Assert.Equal("Pixel Forge", cut.Find(".company-name input").GetAttribute("value")));
    cut.Find(".company-note textarea").Change("draft note");
    cut.Find(".company-name input").Input("Pixel Forge Studio");

    cut.Find(".company-save").Click();

    cut.WaitForAssertion(() => Assert.Equal("Pixel Forge Studio", cut.Find("h1").TextContent.Trim()));
    Assert.Equal("Pixel Forge Studio", (await Service.FindBySlugAsync("pixel-forge"))!.Name);
    Assert.Equal("draft note", cut.Find(".company-note textarea").GetAttribute("value"));
  }

  [Theory]
  [InlineData(".company-website", "https://pixelforge.example.com/")]
  [InlineData(".company-careers", "https://pixelforge.example.com/careers")]
  [InlineData(".company-linkedin", "https://www.linkedin.com/company/pixel-forge")]
  public async Task Input_UrlField_ShowsOpenLink(string field, string url)
  {
    Context.Render<MudPopoverProvider>();
    var cut = Context.Render<CompanyPage>();

    await UrlFieldProbe.TypeAsync(cut, field, url);

    UrlFieldProbe.AssertOpens(cut, field, url);
  }

  private async Task WaitForCompanyAsync(string slug)
  {
    for (var attempt = 0; attempt < 50; attempt++)
    {
      if (await Service.FindBySlugAsync(slug) is not null)
      {
        return;
      }

      await Task.Delay(100);
    }

    Assert.NotNull(await Service.FindBySlugAsync(slug));
  }
}
