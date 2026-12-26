using Bunit;
using Karajob.Tests.Web.Components.Shared;
using Karajob.Web.Components.Companies;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Companies;

public class NewCompanyPageTests : CompanyWebFixture
{
  [Fact]
  public void TypeName_FillsSlugWithSlugifiedName()
  {
    var cut = Render();

    cut.Find(".company-name input").Input("Pixel Forge");

    cut.WaitForAssertion(() => Assert.Equal("pixel-forge", SlugValue(cut)));
  }

  [Fact]
  public void TypeName_AfterSlugEditedByHand_KeepsSlug()
  {
    var cut = Render();
    cut.Find(".company-slug input").Input("my-slug");

    cut.Find(".company-name input").Input("Pixel Forge");

    cut.WaitForAssertion(() => Assert.Equal("Pixel Forge", cut.Find(".company-name input").GetAttribute("value")));
    Assert.Equal("my-slug", SlugValue(cut));
  }

  [Fact]
  public async Task Create_BlankName_ShowsErrorAndPersistsNothing()
  {
    var cut = Render();
    cut.Find(".company-slug input").Input("pixel-forge");

    cut.Find(".company-save").Click();

    cut.WaitForAssertion(() => Assert.Contains("Name is required", cut.Markup));
    Assert.Empty(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task Create_SlugTaken_ShowsOtherCompanyName()
  {
    await Service.CreateAsync(Input("pixel-forge", "Taken Studio"));
    var cut = Render();
    cut.Find(".company-name input").Input("Pixel Forge");

    cut.Find(".company-save").Click();

    cut.WaitForAssertion(() => Assert.Contains("Taken Studio", cut.Markup));
    Assert.Single(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task Blur_AfterSlugTaken_KeepsError()
  {
    await Service.CreateAsync(Input("pixel-forge", "Taken Studio"));
    var cut = Render();
    cut.Find(".company-name input").Input("Pixel Forge");
    cut.Find(".company-save").Click();
    cut.WaitForAssertion(() => Assert.Contains("Taken Studio", cut.Markup));

    cut.Find(".company-slug input").Blur();

    Assert.Contains("Taken Studio", cut.Find(".company-slug").TextContent);
    Assert.NotEmpty(cut.FindAll(".company-slug .mud-input-error"));
  }

  [Fact]
  public async Task Create_Valid_PersistsCompanyAndNavigatesToIt()
  {
    var cut = Render();
    var navigation = Context.Services.GetRequiredService<NavigationManager>();
    cut.Find(".company-name input").Input("Pixel Forge");
    cut.Find(".company-website input").Input("https://pixelforge.example/about");

    cut.Find(".company-save").Click();

    var found = await WaitForCompanyAsync(c => c.Name == "Pixel Forge");
    Assert.Equal("https://pixelforge.example/about", found.Website);
    cut.WaitForAssertion(() => Assert.EndsWith("/companies/pixel-forge", navigation.Uri));
  }

  [Fact]
  public void Input_Website_ShowsOpenLink()
  {
    Context.Render<MudPopoverProvider>();
    var cut = Render();

    cut.Find(".url-field .company-website input").Input("https://pixelforge.example/about");

    UrlFieldProbe.AssertOpens(cut, ".company-website", "https://pixelforge.example/about");
  }

  [Fact]
  public void Render_HasNoOtherCompanyFields()
  {
    var cut = Render();

    Assert.Empty(cut.FindAll(
      ".company-linkedin, .company-careers, .company-ats, .company-ats-slug, .company-domains, .company-aliases, "
      + ".company-locations, .company-description, .company-note, .company-blacklist"));
  }

  private IRenderedComponent<NewCompanyPage> Render()
  {
    var cut = Context.Render<NewCompanyPage>();
    cut.WaitForElement(".company-save");
    return cut;
  }

  private static string? SlugValue(IRenderedComponent<NewCompanyPage> cut)
  {
    return cut.Find(".company-slug input").GetAttribute("value");
  }
}
