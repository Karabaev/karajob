using Bunit;
using Karajob.Application.Catalogs;
using Karajob.Web.Components.Catalogs;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Karajob.Tests.Web.Components.Catalogs;

public class CatalogMultiAutocompleteTests : IAsyncLifetime
{
  private static readonly CatalogListItem Unity = new(Guid.NewGuid(), "Unity Developer", null);
  private static readonly CatalogListItem Unreal = new(Guid.NewGuid(), "Unreal Developer", null);
  private static readonly CatalogListItem Artist = new(Guid.NewGuid(), "Technical Artist", null);
  private static readonly CatalogListItem Producer = new(Guid.NewGuid(), "Producer", null);
  private static readonly IReadOnlyList<CatalogListItem> Items = [Unity, Unreal, Artist, Producer];

  private const string SerbiaFlag = "https://flagcdn.com/rs.svg";
  private static readonly CatalogListItem Serbia = new(Guid.NewGuid(), "Serbia", "rs", IconUrl: "https://flagcdn.com/rs.svg");
  private static readonly CatalogListItem Usa = new(Guid.NewGuid(), "USA", "us", IconUrl: "https://flagcdn.com/us.svg");
  private static readonly CatalogListItem Nowhere = new(Guid.NewGuid(), "Nowhere", null);
  private static readonly IReadOnlyList<CatalogListItem> Countries = [Serbia, Usa, Nowhere];

  private readonly BunitContext context = new();
  private readonly List<IReadOnlyCollection<Guid>> changes = [];

  [Fact]
  public void Render_WithClass_ShowsAutocompleteCarryingIt()
  {
    var cut = Render();

    Assert.Contains("my-field", Autocomplete(cut).Instance.Class);
  }

  [Fact]
  public async Task SearchFunc_EmptyText_OffersItemsNeitherSelectedNorExcluded()
  {
    var cut = Render([Unreal.Id], [Unity.Id]);

    var found = await Autocomplete(cut).Instance.SearchFunc!(null, CancellationToken.None)!;

    Assert.Equal<Guid?>([Artist.Id, Producer.Id], found);
  }

  [Fact]
  public async Task SearchFunc_Text_FiltersByNameAndSkipsSelectedAndExcluded()
  {
    var cut = Render([Unreal.Id]);

    var found = await Autocomplete(cut).Instance.SearchFunc!("develop", CancellationToken.None)!;

    Assert.Equal<Guid?>([Unity.Id], found);
  }

  [Fact]
  public void Render_SelectedValues_ShowsOneNamedChipPerValue()
  {
    var cut = Render([Unreal.Id, Artist.Id]);

    Assert.Equal(2, cut.FindComponents<MudChip<Guid>>().Count);
    Assert.Equal(["Technical Artist", "Unreal Developer"], ChipTexts(cut).Order());
  }

  [Fact]
  public void Render_NoValues_ShowsNoChips()
  {
    var cut = Render();

    Assert.NotNull(Autocomplete(cut));
    Assert.Empty(cut.FindComponents<MudChip<Guid>>());
  }

  [Fact]
  public async Task Pick_Item_RaisesValuesChangedWithOldValuesPlusIt()
  {
    var cut = Render([Unreal.Id]);

    await PickAsync(cut, Artist.Id);

    var values = Assert.Single(changes);
    Assert.Equal([Unreal.Id, Artist.Id], values);
  }

  [Fact]
  public async Task Pick_Item_ClearsTheInput()
  {
    var cut = Render();

    await PickAsync(cut, Artist.Id);

    cut.WaitForAssertion(() => Assert.Equal("", cut.Find("input").GetAttribute("value") ?? ""));
    Assert.Single(changes);
  }

  [Fact]
  public async Task Pick_TwoItemsInARow_AccumulatesThem()
  {
    var cut = Render();

    await PickAsync(cut, Artist.Id);
    cut.Render(p => p.Add(c => c.Values, changes[^1]));
    await PickAsync(cut, Producer.Id);

    Assert.Equal([Artist.Id, Producer.Id], changes[^1]);
  }

  [Fact]
  public async Task AutocompleteValue_Cleared_DoesNotRaiseValuesChanged()
  {
    var cut = Render([Unreal.Id]);
    var autocomplete = Autocomplete(cut);

    await cut.InvokeAsync(() => autocomplete.Instance.ValueChanged.InvokeAsync(null));

    Assert.Empty(changes);
  }

  [Fact]
  public void Chip_CloseClicked_RaisesValuesChangedWithoutIt()
  {
    var cut = Render([Unreal.Id, Artist.Id]);

    var chip = cut.FindAll(".my-chip").Single(c => c.TextContent.Trim() == "Unreal Developer");
    chip.QuerySelector(".mud-chip-close-button")!.Click();

    cut.WaitForAssertion(() => Assert.Equal([Artist.Id], Assert.Single(changes)));
  }

  [Fact]
  public void Render_FieldParameters_ArePassedThrough()
  {
    var cut = context.Render<CatalogMultiAutocomplete>(p => p
      .Add(c => c.Items, Items)
      .Add(c => c.Label, "Additional roles")
      .Add(c => c.HelperText, "Optional")
      .Add(c => c.Error, true)
      .Add(c => c.ErrorText, "Role not found"));

    var autocomplete = Autocomplete(cut).Instance;

    Assert.Equal("Additional roles", autocomplete.Label);
    Assert.Equal("Optional", autocomplete.HelperText);
    Assert.True(autocomplete.Error);
    Assert.Equal("Role not found", autocomplete.ErrorText);
  }

  [Fact]
  public void Render_ShowIcons_ShowsFlagOnEachChipThatHasACode()
  {
    var cut = RenderFlags([Serbia.Id, Nowhere.Id]);

    var chips = cut.FindAll(".my-chip");
    var serbia = chips.Single(c => c.TextContent.Contains("Serbia"));
    Assert.Equal(SerbiaFlag, serbia.QuerySelector("img")?.GetAttribute("src"));
    Assert.Null(chips.Single(c => c.TextContent.Contains("Nowhere")).QuerySelector("img"));
  }

  [Fact]
  public void Render_ShowIconsOff_ShowsNoFlagImages()
  {
    var cut = RenderFlags([Serbia.Id], showFlags: false);

    Assert.Single(cut.FindAll(".my-chip"));
    Assert.Empty(cut.FindAll("img"));
  }

  [Fact]
  public async Task OpenMenu_ShowIcons_ListsFlagBeforeEachNameThatHasACode()
  {
    var popovers = context.Render<MudPopoverProvider>();
    var cut = RenderFlags([]);

    await cut.InvokeAsync(() => Autocomplete(cut).Instance.OpenMenuAsync());

    popovers.WaitForAssertion(() =>
    {
      var items = popovers.FindAll(".mud-list-item");
      Assert.Equal(3, items.Count);
      Assert.Equal(SerbiaFlag, items[0].QuerySelector("img")?.GetAttribute("src"));
      Assert.True(items[0].InnerHtml.IndexOf("<img", StringComparison.Ordinal) < items[0].InnerHtml.IndexOf("Serbia", StringComparison.Ordinal));
      Assert.Null(items[2].QuerySelector("img"));
    });
  }

  private IRenderedComponent<CatalogMultiAutocomplete> RenderFlags(IReadOnlyCollection<Guid> values, bool showFlags = true)
  {
    return context.Render<CatalogMultiAutocomplete>(p => p
      .Add(c => c.Items, Countries)
      .Add(c => c.Label, "Locations")
      .Add(c => c.ChipClass, "my-chip")
      .Add(c => c.ShowIcons, showFlags)
      .Add(c => c.Values, values));
  }

  public Task InitializeAsync()
  {
    return Task.CompletedTask;
  }

  // MudBlazor services are IAsyncDisposable only, and xUnit v2 disposes test classes synchronously.
  public async Task DisposeAsync()
  {
    await context.DisposeAsync();
  }

  private IRenderedComponent<CatalogMultiAutocomplete> Render(
    IReadOnlyCollection<Guid>? values = null,
    IReadOnlyCollection<Guid>? excludedIds = null)
  {
    return context.Render<CatalogMultiAutocomplete>(p => p
      .Add(c => c.Items, Items)
      .Add(c => c.Label, "Roles")
      .Add(c => c.Class, "my-field")
      .Add(c => c.ChipClass, "my-chip")
      .Add(c => c.Values, values ?? [])
      .Add(c => c.ExcludedIds, excludedIds ?? [])
      .Add(c => c.ValuesChanged, changed => changes.Add(changed)));
  }

  private static IRenderedComponent<MudAutocomplete<Guid?>> Autocomplete(IRenderedComponent<CatalogMultiAutocomplete> cut)
  {
    return cut.FindComponent<MudAutocomplete<Guid?>>();
  }

  private static async Task PickAsync(IRenderedComponent<CatalogMultiAutocomplete> cut, Guid id)
  {
    var autocomplete = Autocomplete(cut);
    await cut.InvokeAsync(() => autocomplete.Instance.SelectOptionAsync(id));
  }

  private static IEnumerable<string> ChipTexts(IRenderedComponent<CatalogMultiAutocomplete> cut)
  {
    return cut.FindAll(".my-chip").Select(c => c.TextContent.Trim());
  }

  public CatalogMultiAutocompleteTests()
  {
    context.JSInterop.Mode = JSRuntimeMode.Loose;
    context.Services.AddMudServices();
    context.Services.AddLocalization();
  }
}
