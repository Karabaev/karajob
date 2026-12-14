using Bunit;
using Karajob.Application.Companies;
using Karajob.Web.Components.Companies;
using Karajob.Web.Components.Shared;

namespace Karajob.Tests.Web.Components.Companies;

public class CompanyPageLinkedInTests : CompanyWebFixture
{
  private const string Link = "https://www.linkedin.com/company/pixel-forge";

  [Fact]
  public async Task Render_ExistingCompany_ShowsStoredLinkedInUrl()
  {
    await CreateWithLinkAsync();

    var cut = Context.Render<CompanyPage>(p => p.Add(c => c.Slug, "pixel-forge"));

    cut.WaitForAssertion(() => Assert.Equal(Link, cut.Find(".company-linkedin input").GetAttribute("value")));
  }

  [Fact]
  public async Task Save_TypedLinkedInUrl_PersistsIt()
  {
    var cut = Context.Render<CompanyPage>();
    cut.Find(".company-name input").Input("Pixel Forge");
    cut.WaitForAssertion(() => Assert.Equal("pixel-forge", cut.Find(".company-slug input").GetAttribute("value")));
    cut.Find(".company-linkedin input").Input(Link);

    cut.Find(".company-save").Click();

    for (var attempt = 0; attempt < 50 && await Service.FindBySlugAsync("pixel-forge") is null; attempt++)
    {
      await Task.Delay(100);
    }

    Assert.Equal(Link, (await Service.FindBySlugAsync("pixel-forge"))?.LinkedInUrl);
  }

  [Fact]
  public async Task Save_ExistingCompanyWithUntouchedLinkedInUrl_KeepsIt()
  {
    await CreateWithLinkAsync();
    var cut = Context.Render<CompanyPage>(p => p.Add(c => c.Slug, "pixel-forge"));
    cut.WaitForAssertion(() => Assert.Equal("Pixel Forge", cut.Find(".company-name input").GetAttribute("value")));
    cut.Find(".company-name input").Input("Pixel Forge Studio");

    cut.Find(".company-save").Click();

    cut.WaitForAssertion(() => Assert.Equal("Pixel Forge Studio", cut.Find("h1").TextContent.Trim()));
    Assert.Equal(Link, (await Service.FindBySlugAsync("pixel-forge"))!.LinkedInUrl);
  }

  [Fact]
  public async Task Save_InvalidLinkedInUrl_ShowsFieldErrorAndSavesNothing()
  {
    await CreateWithLinkAsync();
    var cut = Context.Render<CompanyPage>(p => p.Add(c => c.Slug, "pixel-forge"));
    cut.WaitForAssertion(() => Assert.Equal("Pixel Forge", cut.Find(".company-name input").GetAttribute("value")));
    cut.Find(".company-name input").Input("Pixel Forge Studio");
    cut.Find(".company-linkedin input").Input("https://example.com/company/acme");

    cut.Find(".company-save").Click();

    cut.WaitForAssertion(() => Assert.True(cut.FindComponents<UrlField>().Single(f => f.Instance.Class == "company-linkedin").Instance.Error));
    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal("Pixel Forge", found!.Name);
    Assert.Equal(Link, found.LinkedInUrl);
  }

  private async Task CreateWithLinkAsync()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge") with { LinkedInUrl = Link });
  }
}
