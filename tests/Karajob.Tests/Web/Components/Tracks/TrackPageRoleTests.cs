using Bunit;
using Karajob.Application.Tracks;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Components.Catalogs;
using Karajob.Web.Components.Tracks;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Tracks;

public class TrackPageRoleTests : TrackWebFixture
{
  private const string Chip = ".track-additional-role";

  private static readonly Guid Unity = SeedData.UnityDeveloperRoleId;
  private static readonly Guid Unreal = SeedData.UnrealDeveloperRoleId;

  [Fact]
  public void Render_NewTrack_ShowsPrimaryAndAdditionalRoleFields()
  {
    var cut = Context.Render<TrackPage>();

    cut.WaitForAssertion(() =>
    {
      Assert.Equal("Primary role", PrimaryField(cut).Instance.Label);
      var additional = AdditionalField(cut).Instance;
      Assert.Equal("Additional roles", additional.Label);
      Assert.Equal("track-additional-role", additional.ChipClass);
    });
    Assert.Empty(cut.FindAll(Chip));
    Assert.True(
      cut.Markup.IndexOf("track-role", StringComparison.Ordinal) < cut.Markup.IndexOf("track-additional-roles", StringComparison.Ordinal));
  }

  [Fact]
  public async Task SelectPrimaryRole_ExcludesItFromAdditionalRoles()
  {
    var cut = Context.Render<TrackPage>();

    await SelectPrimaryAsync(cut, Unreal);

    cut.WaitForAssertion(() => Assert.Contains(Unreal, AdditionalField(cut).Instance.ExcludedIds));
  }

  [Fact]
  public async Task Save_NewTrackWithBothRoleFields_PersistsPrimaryAndAdditionalRoles()
  {
    var cut = Context.Render<TrackPage>();
    await SelectPrimaryAsync(cut, Unity);
    await PickAdditionalAsync(cut, Unreal);
    cut.WaitForAssertion(() => Assert.Equal(["Unreal Developer"], ChipTexts(cut)));

    ClickSave(cut);

    var deadline = DateTime.UtcNow.AddSeconds(5);
    IReadOnlyList<TrackListItem> items = [];
    while (DateTime.UtcNow < deadline && items.Count == 0)
    {
      items = await Service.ListAsync();
      await Task.Delay(50);
    }

    var saved = await Service.FindAsync(Assert.Single(items).Id);
    Assert.Equal(Unity, saved!.RoleId);
    Assert.Equal([Unreal], saved.AdditionalRoleIds);
    cut.WaitForAssertion(() => Assert.Equal(["Unreal Developer"], ChipTexts(cut)));
  }

  [Fact]
  public async Task Render_ExistingTrack_ShowsAdditionalRoleChips()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { AdditionalRoleIds = [Unreal] });

    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() => Assert.Equal(["Unreal Developer"], ChipTexts(cut)));
    Assert.Equal<Guid?>(Unity, PrimaryField(cut).Instance.Value);
  }

  [Fact]
  public async Task Save_AdditionalRoleChipRemoved_PersistsWithoutIt()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { AdditionalRoleIds = [Unreal] });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Single(cut.FindAll(Chip)));
    cut.Find(Chip).QuerySelector(".mud-chip-close-button")!.Click();
    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(Chip)));

    ClickSave(cut);

    await cut.WaitForAssertionAsync(async () => Assert.Empty((await Service.FindAsync(created.Id))!.AdditionalRoleIds));
  }

  [Fact]
  public async Task SelectPrimaryRole_AmongAdditionalOnes_RemovesItFromThem()
  {
    var cut = Context.Render<TrackPage>();
    await SelectPrimaryAsync(cut, Unity);
    await PickAdditionalAsync(cut, Unreal);
    cut.WaitForAssertion(() => Assert.Single(cut.FindAll(Chip)));

    await SelectPrimaryAsync(cut, Unreal);

    cut.WaitForAssertion(() =>
    {
      Assert.Empty(cut.FindAll(Chip));
      Assert.Empty(AdditionalField(cut).Instance.Values);
    });
    Assert.Equal("Unreal Developer RU", cut.Find(".track-name input").GetAttribute("value"));
  }

  [Fact]
  public async Task Save_OnlyAdditionalRoleSelected_ShowsRoleErrorAndPersistsNothing()
  {
    var cut = Context.Render<TrackPage>();
    cut.WaitForElement(".track-name input").Input("Some name");
    await PickAdditionalAsync(cut, Unreal);

    ClickSave(cut);

    cut.WaitForAssertion(() => Assert.Contains("Role is required", cut.Markup));
    Assert.Empty(await Service.ListAsync());
  }

  [Fact]
  public void Render_RussianCulture_ShowsRussianRoleLabels()
  {
    using var _ = TestCulture.Use(TestCulture.Russian);

    var cut = Context.Render<TrackPage>();

    cut.WaitForAssertion(() =>
    {
      Assert.Equal("Основная роль", PrimaryField(cut).Instance.Label);
      Assert.Equal("Дополнительные роли", AdditionalField(cut).Instance.Label);
    });
  }

  private static void ClickSave(IRenderedComponent<TrackPage> cut)
  {
    cut.WaitForAssertion(() => cut.Find(".track-save").Click());
  }

  private static IRenderedComponent<CatalogAutocomplete> PrimaryField(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindComponents<CatalogAutocomplete>().Single(c => c.Instance.Class == "track-role");
  }

  private static IRenderedComponent<CatalogMultiAutocomplete> AdditionalField(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindComponents<CatalogMultiAutocomplete>().Single(c => c.Instance.Class == "track-additional-roles");
  }

  private static async Task SelectPrimaryAsync(IRenderedComponent<TrackPage> cut, Guid roleId)
  {
    cut.WaitForElement(".track-role");
    var field = PrimaryField(cut).FindComponent<MudAutocomplete<Guid?>>();
    await cut.InvokeAsync(() => field.Instance.SelectOptionAsync(roleId));
  }

  private static async Task PickAdditionalAsync(IRenderedComponent<TrackPage> cut, Guid roleId)
  {
    cut.WaitForElement(".track-additional-roles");
    var field = AdditionalField(cut).FindComponent<MudAutocomplete<Guid?>>();
    await cut.InvokeAsync(() => field.Instance.SelectOptionAsync(roleId));
  }

  private static List<string> ChipTexts(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindAll(Chip).Select(c => c.TextContent.Trim()).ToList();
  }
}
