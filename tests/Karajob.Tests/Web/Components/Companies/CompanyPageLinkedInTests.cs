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
  public async Task Change_Name_KeepsStoredLinkedInUrl()
  {
    await CreateWithLinkAsync();
    var cut = RenderCompanyPage();

    CommitName(cut, "Pixel Forge Studio");

    var found = await WaitForCompanyAsync(c => c.Name == "Pixel Forge Studio");
    Assert.Equal(Link, found.LinkedInUrl);
  }

  [Fact]
  public async Task Change_InvalidLinkedInUrl_ShowsFieldErrorKeepsTypedTextAndSavesNothing()
  {
    await CreateWithLinkAsync();
    var cut = RenderCompanyPage();

    cut.Find(".company-linkedin input").Change("https://example.com/company/acme");

    cut.WaitForAssertion(() => Assert.True(cut.FindComponents<UrlField>().Single(f => f.Instance.Class == "company-linkedin").Instance.Error));
    Assert.Equal("https://example.com/company/acme", cut.Find(".company-linkedin input").GetAttribute("value"));
    Assert.Equal(Link, (await Service.FindBySlugAsync("pixel-forge"))!.LinkedInUrl);
  }

  private async Task CreateWithLinkAsync()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge") with { LinkedInUrl = Link });
  }
}
