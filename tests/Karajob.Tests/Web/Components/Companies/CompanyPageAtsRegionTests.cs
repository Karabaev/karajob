using Bunit;
using Karajob.Domain.Companies;
using Karajob.Web.Components.Companies;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Companies;

public class CompanyPageAtsRegionTests : CompanyWebFixture
{
  [Fact]
  public async Task CareersUrl_EuLeverUrl_FillsBoardFieldsAndPersistsThemTogether()
  {
    var cut = await RenderStoredCompanyAsync();

    cut.Find(".company-careers input").Change("https://jobs.eu.lever.co/acme");

    var found = await WaitForCompanyAsync(company => company.AtsBoardSlug == "acme");
    Assert.Equal("https://jobs.eu.lever.co/acme", found.CareersUrl);
    Assert.Equal(AtsProvider.Lever, found.AtsProvider);
    Assert.Equal(AtsRegion.Eu, found.AtsRegion);
    cut.WaitForAssertion(() =>
    {
      Assert.Equal(AtsProvider.Lever, ProviderSelect(cut).Instance.Value);
      Assert.Equal("acme", cut.Find(".company-ats-slug input").GetAttribute("value"));
      Assert.Equal(AtsRegion.Eu, RegionSelect(cut).Instance.Value);
    });
  }

  [Fact]
  public async Task Provider_ChangedFromLeverToAshby_HidesRegionSelect()
  {
    var cut = await RenderStoredCompanyAsync();
    await SelectProviderAsync(cut, AtsProvider.Lever);
    cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".company-ats-region")));

    await SelectProviderAsync(cut, AtsProvider.Ashby);

    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".company-ats-region")));
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task IncompleteBoard_ShowsHintWithoutErrorAndOtherFieldsStillSave(bool providerChosen)
  {
    var cut = await RenderStoredCompanyAsync();

    if (providerChosen)
    {
      await SelectProviderAsync(cut, AtsProvider.Lever);
    }
    else
    {
      cut.Find(".company-ats-slug input").Change("acme");
    }

    cut.WaitForElement(".company-ats-hint");
    cut.Find(".company-linkedin input").Change("https://www.linkedin.com/company/pixel-forge");
    var found = await WaitForCompanyAsync(company => company.LinkedInUrl is not null);
    Assert.Null(found.AtsProvider);
    Assert.Null(found.AtsBoardSlug);
    Assert.Empty(cut.FindAll(".mud-input-error"));
    Assert.Single(cut.FindAll(".company-ats-hint"));
  }

  [Fact]
  public async Task CompletingProviderAndSlug_PersistsProviderSlugAndRegion()
  {
    var cut = await RenderStoredCompanyAsync();
    await SelectProviderAsync(cut, AtsProvider.Lever);
    cut.WaitForElement(".company-ats-region");
    await cut.InvokeAsync(() => RegionSelect(cut).Instance.ValueChanged.InvokeAsync(AtsRegion.Eu));

    cut.Find(".company-ats-slug input").Change("acme");

    var found = await WaitForCompanyAsync(company => company.AtsBoardSlug == "acme");
    Assert.Equal(AtsProvider.Lever, found.AtsProvider);
    Assert.Equal(AtsRegion.Eu, found.AtsRegion);
    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".company-ats-hint")));
  }

  private async Task<IRenderedComponent<CompanyPage>> RenderStoredCompanyAsync()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge"));
    return RenderCompanyPage();
  }

  private static Task SelectProviderAsync(IRenderedComponent<CompanyPage> cut, AtsProvider provider)
  {
    return cut.InvokeAsync(() => ProviderSelect(cut).Instance.ValueChanged.InvokeAsync(provider));
  }

  private static IRenderedComponent<MudSelect<AtsProvider?>> ProviderSelect(IRenderedComponent<CompanyPage> cut)
  {
    return cut.FindComponents<MudSelect<AtsProvider?>>().Single();
  }

  private static IRenderedComponent<MudSelect<AtsRegion>> RegionSelect(IRenderedComponent<CompanyPage> cut)
  {
    return cut.FindComponents<MudSelect<AtsRegion>>().Single(c => c.Instance.Class!.Contains("company-ats-region"));
  }
}
