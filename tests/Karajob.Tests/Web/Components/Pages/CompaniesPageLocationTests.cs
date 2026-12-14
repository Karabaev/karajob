using Bunit;
using Karajob.Application.Catalogs;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Web.Components.Companies;
using MudBlazor;
using CompaniesPage = Karajob.Web.Components.Pages.Companies;

namespace Karajob.Tests.Web.Components.Pages;

public class CompaniesPageLocationTests : CompanyWebFixture
{
  [Fact]
  public async Task Render_CompanyWithLocations_ShowsChipPerLocationName()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge") with { LocationIds = [SeedData.UsaLocationId, SeedData.EuLocationId] });

    var cut = Context.Render<CompaniesPage>();

    cut.WaitForAssertion(() =>
    {
      var chips = cut.FindComponents<MudChip<string>>().Select(c => c.Markup).ToList();
      Assert.Contains(chips, m => m.Contains("EU"));
      Assert.Contains(chips, m => m.Contains("USA"));
    });
  }

  [Fact]
  public async Task Render_CompanyWithLocations_ShowsEachLocationFlagOnItsChip()
  {
    var noCode = await Catalogs.CreateAsync(CatalogKind.Location, new CatalogInput("Nowhere"));
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge") with { LocationIds = [SeedData.UsaLocationId, SeedData.SerbiaLocationId, noCode.Id] });

    var cut = Context.Render<CompaniesPage>();

    cut.WaitForAssertion(() =>
    {
      var chips = cut.FindComponents<MudChip<string>>();
      Assert.Equal("https://flagcdn.com/us.svg", chips.Single(c => c.Markup.Contains("USA")).Find("img").GetAttribute("src"));
      Assert.Equal("https://flagcdn.com/rs.svg", chips.Single(c => c.Markup.Contains("Serbia")).Find("img").GetAttribute("src"));
      Assert.Empty(chips.Single(c => c.Markup.Contains("Nowhere")).FindAll("img"));
    });
  }

  [Fact]
  public async Task Render_ShowsLocationsColumnHeader()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge"));

    var cut = Context.Render<CompaniesPage>();

    cut.WaitForAssertion(() => Assert.Contains("Locations", cut.Markup));
  }
}
