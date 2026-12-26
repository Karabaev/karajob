using Bunit;
using Karajob.Domain.Tracks;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Components.Catalogs;
using Karajob.Web.Components.Tracks;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Tracks;

public class TrackPageTests : TrackWebFixture
{
  [Fact]
  public async Task SelectRole_ExistingTrack_PersistsRoleAndKeepsName()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU"));
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".track-header .track-name .inline-text-display");
    Assert.Equal<Guid?>(SeedData.UnityDeveloperRoleId, RoleSelect(cut).Instance.Value);

    await SelectRoleAsync(cut, SeedData.UnrealDeveloperRoleId);

    await WaitForTrackAsync(created.Id, t => t.RoleId == SeedData.UnrealDeveloperRoleId && t.Name == "Gamedev EU");
    cut.WaitForAssertion(() => Assert.Equal("Gamedev EU", cut.Find(".track-name .inline-text-display").TextContent.Trim()));
  }

  [Fact]
  public async Task Render_ExistingTrack_ShowsStoredLanguageAndLocations()
  {
    var created = await Service.CreateAsync(
      Input("Gamedev EU") with { LanguageId = SeedData.EnglishLanguageId, LocationIds = [SeedData.EuLocationId, SeedData.SerbiaLocationId] });

    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() =>
    {
      Assert.Equal<Guid?>(SeedData.EnglishLanguageId, LanguageSelect(cut).Instance.Value);
      Assert.Equal(
        new[] { SeedData.EuLocationId, SeedData.SerbiaLocationId }.Order(),
        LocationsField(cut).Instance.Values.Order());
    });
  }

  [Fact]
  public async Task Render_ExistingTrack_LabelsPlatformsAndEnginesFields()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU"));

    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() =>
    {
      Assert.Equal("Platforms", PlatformsSelect(cut).Instance.Label);
      Assert.Equal("Engines", EnginesSelect(cut).Instance.Label);
    });
  }

  [Fact]
  public async Task Render_ExistingTrack_ShowsStoredPlatforms()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { PlatformIds = [SeedData.PcPlatformId, SeedData.VrPlatformId] });

    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal(
      new[] { SeedData.PcPlatformId, SeedData.VrPlatformId }.Order(),
      PlatformsSelect(cut).Instance.Values.Order()));
  }

  [Fact]
  public async Task Render_ExistingTrack_ShowsStoredEngines()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { EngineIds = [SeedData.UnityEngineId, SeedData.UnrealEngineId] });

    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal(
      new[] { SeedData.UnityEngineId, SeedData.UnrealEngineId }.Order(),
      EnginesSelect(cut).Instance.Values.Order()));
  }

  [Fact]
  public async Task Render_DraftTrack_DoesNotShowCriteriaCard()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU"));
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".track-status");

    Assert.Empty(cut.FindAll(".track-criteria"));
  }

  [Fact]
  public async Task Render_ActiveTrack_ShowsCriteriaCard()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { Status = TrackStatus.Active });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForElement(".track-criteria .criteria-market");
  }

  [Fact]
  public async Task Render_ExistingTrackLocations_ShowsAChipWithFlagPerLocation()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { LocationIds = [SeedData.EuLocationId] });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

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
  public async Task Save_ExistingTrackLocationPickedAndChipRemoved_PersistsTheRest()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { LocationIds = [SeedData.EuLocationId] });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Single(LocationsField(cut).FindComponents<MudChip<Guid>>()));
    var input = LocationsField(cut).FindComponent<MudAutocomplete<Guid?>>();
    await cut.InvokeAsync(() => input.Instance.SelectOptionAsync(SeedData.SerbiaLocationId));
    cut.WaitForAssertion(() => Assert.Equal(2, LocationsField(cut).FindComponents<MudChip<Guid>>().Count));

    var eu = LocationsField(cut).FindComponents<MudChip<Guid>>().Single(c => c.Markup.Contains("EU"));
    eu.Find(".mud-chip-close-button").Click();
    cut.WaitForAssertion(() => Assert.Equal([SeedData.SerbiaLocationId], LocationsField(cut).Instance.Values));

    await WaitForTrackAsync(created.Id, t => t.LocationIds.SequenceEqual([SeedData.SerbiaLocationId]));
  }

  private static async Task SelectRoleAsync(IRenderedComponent<TrackPage> cut, Guid roleId)
  {
    cut.WaitForElement(".track-role");
    var select = RoleSelect(cut);
    await cut.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync(roleId));
  }

  private static IRenderedComponent<MudAutocomplete<Guid?>> RoleSelect(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindComponents<MudAutocomplete<Guid?>>().Single(c => c.Instance.Class!.Contains("track-role"));
  }

  private static IRenderedComponent<MudAutocomplete<Guid?>> LanguageSelect(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindComponents<MudAutocomplete<Guid?>>().Single(c => c.Instance.Class!.Contains("track-language"));
  }

  private static IRenderedComponent<CatalogMultiAutocomplete> PlatformsSelect(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindComponents<CatalogMultiAutocomplete>().Single(c => c.Instance.Class!.Contains("track-platforms"));
  }

  private static IRenderedComponent<CatalogMultiAutocomplete> EnginesSelect(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindComponents<CatalogMultiAutocomplete>().Single(c => c.Instance.Class!.Contains("track-engines"));
  }

  private static IRenderedComponent<CatalogMultiAutocomplete> LocationsField(IRenderedComponent<TrackPage> cut)
  {
    return Assert.Single(cut.FindComponents<CatalogMultiAutocomplete>(), c => c.Instance.Class?.Contains("track-locations") == true);
  }
}
