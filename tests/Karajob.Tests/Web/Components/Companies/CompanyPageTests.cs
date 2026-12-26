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
  public async Task Render_ExistingCompany_ShowsNameInHeader()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge"));

    var cut = RenderCompanyPage();

    Assert.Equal("Pixel Forge", cut.Find(".company-header .company-name .inline-text-display").TextContent.Trim());
  }

  [Fact]
  public async Task Render_ExistingCompany_HasDeleteButNoSaveButtons()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge"));

    var cut = RenderCompanyPage();

    Assert.Single(cut.FindAll(".company-header .company-delete"));
    Assert.Empty(cut.FindAll(".company-save"));
    Assert.Empty(cut.FindAll(".note-save"));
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
  public async Task CommitName_ExistingCompany_KeepsUnsavedNote()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge"));
    var cut = RenderCompanyPage();
    cut.Find(".company-note textarea").Input("draft note");

    CommitName(cut, "Pixel Forge Studio");

    await WaitForCompanyAsync(c => c.Name == "Pixel Forge Studio");
    cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".company-saved")));
    Assert.Contains("draft note", cut.Find(".company-note .markdown-field-preview").TextContent);
    Assert.Null((await Service.FindBySlugAsync("pixel-forge"))!.Note);
  }

  [Theory]
  [InlineData(".company-website", "https://pixelforge.example.com/")]
  [InlineData(".company-careers", "https://pixelforge.example.com/careers")]
  [InlineData(".company-linkedin", "https://www.linkedin.com/company/pixel-forge")]
  public async Task Change_UrlField_ShowsOpenLink(string field, string url)
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge"));
    Context.Render<MudPopoverProvider>();
    var cut = RenderCompanyPage();

    cut.Find($".url-field {field} input").Change(url);

    UrlFieldProbe.AssertOpens(cut, field, url);
  }
}
