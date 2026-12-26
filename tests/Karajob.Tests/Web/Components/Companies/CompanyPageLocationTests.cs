using Bunit;
using Karajob.Application.Companies;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Components.Catalogs;
using Karajob.Web.Components.Companies;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Companies;

public class CompanyPageLocationTests : CompanyWebFixture
{
  [Fact]
  public async Task Render_ExistingCompany_ShowsStoredLocations()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge") with { LocationIds = [SeedData.EuLocationId, SeedData.SerbiaLocationId] });

    var cut = Context.Render<CompanyPage>(p => p.Add(c => c.Slug, "pixel-forge"));

    cut.WaitForAssertion(() => Assert.Equal(
      new[] { SeedData.EuLocationId, SeedData.SerbiaLocationId }.Order(),
      LocationsField(cut).Instance.Values.Order()));
  }

  [Fact]
  public async Task Save_ChangedLocations_PersistsNewSelection()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge") with { LocationIds = [SeedData.EuLocationId] });
    var cut = RenderCompanyPage();

    await cut.InvokeAsync(() => LocationsField(cut).Instance.ValuesChanged.InvokeAsync([SeedData.UsaLocationId, SeedData.SerbiaLocationId]));

    await WaitForLocationsAsync([SeedData.SerbiaLocationId, SeedData.UsaLocationId]);
  }

  [Fact]
  public async Task Render_ExistingCompanyLocations_ShowsAChipWithFlagPerLocation()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge") with { LocationIds = [SeedData.EuLocationId] });
    var cut = Context.Render<CompanyPage>(p => p.Add(c => c.Slug, "pixel-forge"));

    cut.WaitForAssertion(() =>
    {
      var field = LocationsField(cut);
      Assert.True(field.Instance.ShowIcons);
      var chip = Assert.Single(field.FindComponents<MudChip<Guid>>());
      Assert.Contains("EU", chip.Markup);
      Assert.Equal("https://flagcdn.com/eu.svg", chip.Find("img").GetAttribute("src"));
    });
  }

  [Fact]
  public async Task Save_ExistingCompanyLocationPickedAndChipRemoved_PersistsTheRest()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge") with { LocationIds = [SeedData.EuLocationId] });
    var cut = Context.Render<CompanyPage>(p => p.Add(c => c.Slug, "pixel-forge"));

    cut.WaitForAssertion(() => Assert.Single(LocationsField(cut).FindComponents<MudChip<Guid>>()));
    var input = LocationsField(cut).FindComponent<MudAutocomplete<Guid?>>();
    await cut.InvokeAsync(() => input.Instance.SelectOptionAsync(SeedData.SerbiaLocationId));
    cut.WaitForAssertion(() => Assert.Equal(2, LocationsField(cut).FindComponents<MudChip<Guid>>().Count));

    var eu = LocationsField(cut).FindComponents<MudChip<Guid>>().Single(c => c.Markup.Contains("EU"));
    eu.Find(".mud-chip-close-button").Click();
    cut.WaitForAssertion(() => Assert.Equal([SeedData.SerbiaLocationId], LocationsField(cut).Instance.Values));

    await WaitForLocationsAsync([SeedData.SerbiaLocationId]);
  }

  private Task<CompanyDetails> WaitForLocationsAsync(IEnumerable<Guid> expected)
  {
    var wanted = expected.Order().ToList();
    return WaitForCompanyAsync(c => c.LocationIds.Order().SequenceEqual(wanted));
  }

  private static IRenderedComponent<CatalogMultiAutocomplete> LocationsField(IRenderedComponent<CompanyPage> cut)
  {
    return Assert.Single(cut.FindComponents<CatalogMultiAutocomplete>(), c => c.Instance.Class?.Contains("company-locations") == true);
  }
}
