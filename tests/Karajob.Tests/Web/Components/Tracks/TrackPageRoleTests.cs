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
  public async Task Render_Track_ShowsPrimaryAndAdditionalRoleFields()
  {
    var cut = await RenderTrackAsync();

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
    var cut = await RenderTrackAsync();

    await SelectPrimaryAsync(cut, Unreal);

    cut.WaitForAssertion(() => Assert.Contains(Unreal, AdditionalField(cut).Instance.ExcludedIds));
  }

  [Fact]
  public async Task PickAdditionalRole_PersistsItWithoutSave()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU"));
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    await PickAdditionalAsync(cut, Unreal);

    var saved = await WaitForTrackAsync(created.Id, t => t.AdditionalRoleIds.Count == 1);
    Assert.Equal(Unity, saved.RoleId);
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
  public async Task RemoveAdditionalRoleChip_PersistsWithoutIt()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { AdditionalRoleIds = [Unreal] });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Single(cut.FindAll(Chip)));

    cut.Find(Chip).QuerySelector(".mud-chip-close-button")!.Click();

    await WaitForTrackAsync(created.Id, t => t.AdditionalRoleIds.Count == 0);
    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(Chip)));
  }

  [Fact]
  public async Task SelectPrimaryRole_AmongAdditionalOnes_PersistsBothChangesTogether()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { AdditionalRoleIds = [Unreal] });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Single(cut.FindAll(Chip)));

    await SelectPrimaryAsync(cut, Unreal);

    var saved = await WaitForTrackAsync(created.Id, t => t.RoleId == Unreal);
    Assert.Empty(saved.AdditionalRoleIds);
    Assert.Equal("Gamedev EU", saved.Name);
    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(Chip)));
  }

  [Fact]
  public async Task ClearPrimaryRole_ShowsRoleErrorAndKeepsStoredRole()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU"));
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".track-role");

    await cut.InvokeAsync(() => PrimaryField(cut).Instance.ValueChanged.InvokeAsync(null));

    cut.WaitForAssertion(() => Assert.Contains("Role is required", cut.Markup));
    Assert.Equal(Unity, (await Service.FindAsync(created.Id))!.RoleId);
  }

  [Fact]
  public async Task Render_RussianCulture_ShowsRussianRoleLabels()
  {
    using var _ = TestCulture.Use(TestCulture.Russian);

    var cut = await RenderTrackAsync();

    cut.WaitForAssertion(() =>
    {
      Assert.Equal("Основная роль", PrimaryField(cut).Instance.Label);
      Assert.Equal("Дополнительные роли", AdditionalField(cut).Instance.Label);
    });
  }

  private async Task<IRenderedComponent<TrackPage>> RenderTrackAsync()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU"));
    return Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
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
