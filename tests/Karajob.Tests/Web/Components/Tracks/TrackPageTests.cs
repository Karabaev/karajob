using Bunit;
using Karajob.Application.Tracks;
using Karajob.Domain.Tracks;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Components.Catalogs;
using Karajob.Web.Components.Tracks;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Tracks;

public class TrackPageTests : TrackWebFixture
{
  [Fact]
  public async Task SelectRole_OnNewPage_FillsNameWithRoleAndUpperCaseLanguage()
  {
    var cut = Context.Render<TrackPage>();

    await SelectRoleAsync(cut, SeedData.UnityDeveloperRoleId);

    cut.WaitForAssertion(() => Assert.Equal("Unity Developer RU", cut.Find(".track-name input").GetAttribute("value")));
  }

  [Fact]
  public async Task SelectLanguage_OnNewPageWithRole_UpdatesSuggestedName()
  {
    var cut = Context.Render<TrackPage>();
    await SelectRoleAsync(cut, SeedData.UnityDeveloperRoleId);

    await SelectLanguageAsync(cut, SeedData.EnglishLanguageId);

    cut.WaitForAssertion(() => Assert.Equal("Unity Developer EN", cut.Find(".track-name input").GetAttribute("value")));
  }

  [Fact]
  public async Task SelectRole_AfterNameEditedManually_KeepsName()
  {
    var cut = Context.Render<TrackPage>();
    cut.WaitForElement(".track-name input").Input("My Own Name");

    await SelectRoleAsync(cut, SeedData.UnityDeveloperRoleId);

    cut.WaitForAssertion(() => Assert.Equal<Guid?>(SeedData.UnityDeveloperRoleId, RoleSelect(cut).Instance.Value));
    Assert.Equal("My Own Name", cut.Find(".track-name input").GetAttribute("value"));
  }

  [Fact]
  public async Task Render_ExistingTrack_ShowsNameAndRoleChangeDoesNotOverwriteIt()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU"));
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Equal("Gamedev EU", cut.Find(".track-name input").GetAttribute("value")));
    Assert.Equal<Guid?>(SeedData.UnityDeveloperRoleId, RoleSelect(cut).Instance.Value);

    await SelectRoleAsync(cut, SeedData.UnrealDeveloperRoleId);

    cut.WaitForAssertion(() => Assert.Equal<Guid?>(SeedData.UnrealDeveloperRoleId, RoleSelect(cut).Instance.Value));
    Assert.Equal("Gamedev EU", cut.Find(".track-name input").GetAttribute("value"));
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
  public async Task Save_ValidNewTrack_PersistsRoleLanguageAndLocations()
  {
    var cut = Context.Render<TrackPage>();
    await SelectRoleAsync(cut, SeedData.UnrealDeveloperRoleId);
    await SelectLanguageAsync(cut, SeedData.EnglishLanguageId);
    await cut.InvokeAsync(() => LocationsField(cut).Instance.ValuesChanged.InvokeAsync([SeedData.EuLocationId, SeedData.UsaLocationId]));
    cut.WaitForAssertion(() => Assert.Equal("Unreal Developer EN", cut.Find(".track-name input").GetAttribute("value")));

    ClickSave(cut);

    var deadline = DateTime.UtcNow.AddSeconds(5);
    IReadOnlyList<TrackListItem> items = [];
    while (DateTime.UtcNow < deadline && items.Count == 0)
    {
      items = await Service.ListAsync();
      await Task.Delay(50);
    }

    var item = Assert.Single(items);
    Assert.Equal("Unreal Developer EN", item.Name);
    Assert.Equal("Unreal Developer", item.Role);
    Assert.Equal("en", item.LanguageCode);
    var saved = await Service.FindAsync(item.Id);
    Assert.Equal(SeedData.UnrealDeveloperRoleId, saved!.RoleId);
    Assert.Equal(SeedData.EnglishLanguageId, saved.LanguageId);
    Assert.Equal(new[] { SeedData.EuLocationId, SeedData.UsaLocationId }.Order(), saved.LocationIds.Order());
  }

  [Fact]
  public void Render_NewTrack_ShowsPlatformsMultiSelectWithLabel()
  {
    var cut = Context.Render<TrackPage>();

    cut.WaitForAssertion(() =>
    {
      var select = PlatformsSelect(cut).Instance;
      Assert.True(select.MultiSelection);
      Assert.Equal("Platforms", select.Label);
    });
  }

  [Fact]
  public async Task Render_ExistingTrack_ShowsStoredPlatforms()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { PlatformIds = [SeedData.PcPlatformId, SeedData.VrPlatformId] });

    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal(
      new[] { SeedData.PcPlatformId, SeedData.VrPlatformId }.Order(),
      PlatformsSelect(cut).Instance.SelectedValues!.Order()));
  }

  [Fact]
  public async Task Save_PlatformsSelectedOnNewPage_PersistsPlatforms()
  {
    var cut = Context.Render<TrackPage>();
    await SelectRoleAsync(cut, SeedData.UnrealDeveloperRoleId);
    await cut.InvokeAsync(() => PlatformsSelect(cut).Instance.SelectedValuesChanged.InvokeAsync([SeedData.PcPlatformId, SeedData.WebPlatformId]));

    ClickSave(cut);

    var deadline = DateTime.UtcNow.AddSeconds(5);
    IReadOnlyList<TrackListItem> items = [];
    while (DateTime.UtcNow < deadline && items.Count == 0)
    {
      items = await Service.ListAsync();
      await Task.Delay(50);
    }

    var saved = await Service.FindAsync(Assert.Single(items).Id);
    Assert.Equal(new[] { SeedData.PcPlatformId, SeedData.WebPlatformId }.Order(), saved!.PlatformIds.Order());
  }

  [Fact]
  public async Task Save_PlatformsChangedOnExistingTrack_ReplacesPlatforms()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { PlatformIds = [SeedData.PcPlatformId] });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Equal([SeedData.PcPlatformId], PlatformsSelect(cut).Instance.SelectedValues!));
    await cut.InvokeAsync(() => PlatformsSelect(cut).Instance.SelectedValuesChanged.InvokeAsync([SeedData.MobilePlatformId]));

    ClickSave(cut);

    var deadline = DateTime.UtcNow.AddSeconds(5);
    var found = await Service.FindAsync(created.Id);
    while (DateTime.UtcNow < deadline && !found!.PlatformIds.Contains(SeedData.MobilePlatformId))
    {
      await Task.Delay(50);
      found = await Service.FindAsync(created.Id);
    }

    Assert.Equal([SeedData.MobilePlatformId], found!.PlatformIds);
  }

  [Fact]
  public void Render_NewTrack_ShowsEnginesMultiSelectWithLabel()
  {
    var cut = Context.Render<TrackPage>();

    cut.WaitForAssertion(() =>
    {
      var select = EnginesSelect(cut).Instance;
      Assert.True(select.MultiSelection);
      Assert.Equal("Engines", select.Label);
    });
  }

  [Fact]
  public async Task Render_ExistingTrack_ShowsStoredEngines()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { EngineIds = [SeedData.UnityEngineId, SeedData.UnrealEngineId] });

    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal(
      new[] { SeedData.UnityEngineId, SeedData.UnrealEngineId }.Order(),
      EnginesSelect(cut).Instance.SelectedValues!.Order()));
  }

  [Fact]
  public async Task Save_EnginesSelectedOnNewPage_PersistsEngines()
  {
    var cut = Context.Render<TrackPage>();
    await SelectRoleAsync(cut, SeedData.UnrealDeveloperRoleId);
    await cut.InvokeAsync(() => EnginesSelect(cut).Instance.SelectedValuesChanged.InvokeAsync([SeedData.UnityEngineId, SeedData.DefoldEngineId]));

    ClickSave(cut);

    var deadline = DateTime.UtcNow.AddSeconds(5);
    IReadOnlyList<TrackListItem> items = [];
    while (DateTime.UtcNow < deadline && items.Count == 0)
    {
      items = await Service.ListAsync();
      await Task.Delay(50);
    }

    var saved = await Service.FindAsync(Assert.Single(items).Id);
    Assert.Equal(new[] { SeedData.UnityEngineId, SeedData.DefoldEngineId }.Order(), saved!.EngineIds.Order());
  }

  [Fact]
  public async Task Save_EnginesChangedOnExistingTrack_ReplacesEngines()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { EngineIds = [SeedData.UnityEngineId] });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Equal([SeedData.UnityEngineId], EnginesSelect(cut).Instance.SelectedValues!));
    await cut.InvokeAsync(() => EnginesSelect(cut).Instance.SelectedValuesChanged.InvokeAsync([SeedData.GodotEngineId]));

    ClickSave(cut);

    var deadline = DateTime.UtcNow.AddSeconds(5);
    var found = await Service.FindAsync(created.Id);
    while (DateTime.UtcNow < deadline && !found!.EngineIds.Contains(SeedData.GodotEngineId))
    {
      await Task.Delay(50);
      found = await Service.FindAsync(created.Id);
    }

    Assert.Equal([SeedData.GodotEngineId], found!.EngineIds);
  }

  [Fact]
  public async Task Save_NoRoleSelected_ShowsRoleErrorAndPersistsNothing()
  {
    var cut = Context.Render<TrackPage>();
    cut.WaitForElement(".track-name input").Input("Some name");

    ClickSave(cut);

    cut.WaitForAssertion(() => Assert.Contains("Role is required", cut.Markup));
    Assert.Empty(await Service.ListAsync());
  }

  [Fact]
  public void Render_NewTrack_DoesNotShowCriteriaCard()
  {
    var cut = Context.Render<TrackPage>();
    cut.WaitForElement(".track-name input");

    Assert.Empty(cut.FindAll(".track-criteria"));
  }

  [Fact]
  public async Task Render_DraftTrack_DoesNotShowCriteriaCard()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU"));
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Equal("Gamedev EU", cut.Find(".track-name input").GetAttribute("value")));

    Assert.Empty(cut.FindAll(".track-criteria"));
  }

  [Fact]
  public async Task Render_ActiveTrack_ShowsCriteriaCard()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { Status = TrackStatus.Active });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForElement(".track-criteria .criteria-market");
  }

  // The form can re-render between Find and Click after an input; a stale button then has no handler.
  [Fact]
  public async Task Render_ExistingTrackLocations_ShowsAChipWithFlagPerLocation()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { LocationIds = [SeedData.EuLocationId] });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() =>
    {
      var field = LocationsField(cut);
      Assert.True(field.Instance.ShowFlags);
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
    ClickSave(cut);

    await cut.WaitForAssertionAsync(async () => Assert.Equal(
      [SeedData.SerbiaLocationId],
      (await Service.FindAsync(created.Id))!.LocationIds));
  }

  private static void ClickSave(IRenderedComponent<TrackPage> cut)
  {
    cut.WaitForAssertion(() => cut.Find(".track-save").Click());
  }

  private static async Task SelectRoleAsync(IRenderedComponent<TrackPage> cut, Guid roleId)
  {
    cut.WaitForElement(".track-role");
    var select = RoleSelect(cut);
    await cut.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync(roleId));
  }

  private static async Task SelectLanguageAsync(IRenderedComponent<TrackPage> cut, Guid languageId)
  {
    cut.WaitForElement(".track-language");
    var select = LanguageSelect(cut);
    await cut.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync(languageId));
  }

  private static IRenderedComponent<MudAutocomplete<Guid?>> RoleSelect(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindComponents<MudAutocomplete<Guid?>>().Single(c => c.Instance.Class!.Contains("track-role"));
  }

  private static IRenderedComponent<MudSelect<Guid?>> LanguageSelect(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindComponents<MudSelect<Guid?>>().Single(c => c.Instance.Class!.Contains("track-language"));
  }

  private static IRenderedComponent<MudSelect<Guid>> PlatformsSelect(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindComponents<MudSelect<Guid>>().Single(c => c.Instance.Class!.Contains("track-platforms"));
  }

  private static IRenderedComponent<MudSelect<Guid>> EnginesSelect(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindComponents<MudSelect<Guid>>().Single(c => c.Instance.Class!.Contains("track-engines"));
  }

  private static IRenderedComponent<CatalogMultiAutocomplete> LocationsField(IRenderedComponent<TrackPage> cut)
  {
    return Assert.Single(cut.FindComponents<CatalogMultiAutocomplete>(), c => c.Instance.Class?.Contains("track-locations") == true);
  }
}
