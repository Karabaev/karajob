using Bunit;
using Karajob.Domain.Companies;
using Karajob.Web.Components.Companies;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Companies;

public class CompanyPageAtsRegionTests : CompanyWebFixture
{
  [Fact]
  public void CareersUrl_EuLeverUrl_FillsProviderSlugAndShowsEuRegion()
  {
    var cut = Context.Render<CompanyPage>();

    cut.Find(".company-careers input").Change("https://jobs.eu.lever.co/acme");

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
    var cut = Context.Render<CompanyPage>();
    await cut.InvokeAsync(() => ProviderSelect(cut).Instance.ValueChanged.InvokeAsync(AtsProvider.Lever));
    cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".company-ats-region")));

    await cut.InvokeAsync(() => ProviderSelect(cut).Instance.ValueChanged.InvokeAsync(AtsProvider.Ashby));

    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".company-ats-region")));
  }

  [Fact]
  public async Task Save_LeverWithEuRegion_PersistsEuRegion()
  {
    var cut = Context.Render<CompanyPage>();
    cut.Find(".company-name input").Input("Pixel Forge");
    cut.WaitForAssertion(() => Assert.Equal("pixel-forge", cut.Find(".company-slug input").GetAttribute("value")));
    cut.Find(".company-careers input").Change("https://jobs.eu.lever.co/acme");
    cut.WaitForAssertion(() => Assert.Equal(AtsRegion.Eu, RegionSelect(cut).Instance.Value));

    cut.Find(".company-save").Click();

    await WaitForRegionAsync(AtsRegion.Eu);
  }

  private async Task WaitForRegionAsync(AtsRegion expected)
  {
    for (var attempt = 0; attempt < 50; attempt++)
    {
      if ((await Service.FindBySlugAsync("pixel-forge"))?.AtsRegion == expected)
      {
        return;
      }

      await Task.Delay(100);
    }

    Assert.Equal(expected, (await Service.FindBySlugAsync("pixel-forge"))?.AtsRegion);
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
