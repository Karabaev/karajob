using Bunit;
using Karajob.Application.Catalogs;
using Karajob.Web.Components.Catalogs;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Karajob.Tests.Web.Components.Catalogs;

public class CatalogAutocompleteTests : IAsyncLifetime
{
  private static readonly CatalogListItem Unity = new(Guid.NewGuid(), "Unity Developer", null);
  private static readonly CatalogListItem Unreal = new(Guid.NewGuid(), "Unreal Developer", null);
  private static readonly CatalogListItem Artist = new(Guid.NewGuid(), "Technical Artist", null);
  private static readonly IReadOnlyList<CatalogListItem> Items = [Unity, Unreal, Artist];

  private readonly BunitContext context = new();

  [Fact]
  public void Render_WithClass_ShowsAutocompleteCarryingIt()
  {
    var cut = Render();

    Assert.Contains("my-field", Autocomplete(cut).Instance.Class);
  }

  [Fact]
  public void Render_WithValue_ShowsSelectedItemName()
  {
    var cut = Render(Unreal.Id);

    cut.WaitForAssertion(() => Assert.Equal("Unreal Developer", cut.Find("input").GetAttribute("value")));
  }

  [Fact]
  public void Render_WithoutValue_ShowsEmptyInput()
  {
    var cut = Render();

    Assert.Equal("", cut.Find("input").GetAttribute("value") ?? "");
  }

  [Fact]
  public void Render_ValueChangedByParent_ShowsNewName()
  {
    var cut = Render(Unreal.Id);

    cut.Render(p => p.Add(c => c.Value, Artist.Id));

    cut.WaitForAssertion(() => Assert.Equal("Technical Artist", cut.Find("input").GetAttribute("value")));
  }

  [Fact]
  public async Task SearchFunc_PartOfName_ReturnsMatchingIds()
  {
    var cut = Render();

    var found = await Autocomplete(cut).Instance.SearchFunc!("developer", CancellationToken.None)!;

    Assert.Equal<Guid?>([Unity.Id, Unreal.Id], found);
  }

  [Fact]
  public async Task OpenMenu_FilledField_ListsAllItems()
  {
    var popovers = context.Render<MudPopoverProvider>();
    var cut = Render(Unreal.Id);

    await cut.InvokeAsync(() => Autocomplete(cut).Instance.OpenMenuAsync());

    popovers.WaitForAssertion(() => Assert.Equal(
      ["Unity Developer", "Unreal Developer", "Technical Artist"],
      popovers.FindAll(".mud-list-item").Select(i => i.TextContent.Trim())));
  }

  [Fact]
  public async Task Enter_OnOpenedFilledField_KeepsTheSelection()
  {
    var picked = new List<Guid?>();
    var popovers = context.Render<MudPopoverProvider>();
    var cut = context.Render<CatalogAutocomplete>(p => p
      .Add(c => c.Items, Items)
      .Add(c => c.Label, "Role")
      .Add(c => c.Value, Unreal.Id)
      .Add(c => c.ValueChanged, value => picked.Add(value)));
    await cut.InvokeAsync(() => Autocomplete(cut).Instance.OpenMenuAsync());
    popovers.WaitForElement(".mud-list-item");

    cut.Find("input").KeyUp(new KeyboardEventArgs { Key = "Enter" });

    Assert.All(picked, value => Assert.Equal(Unreal.Id, value));
    cut.WaitForAssertion(() => Assert.Equal("Unreal Developer", cut.Find("input").GetAttribute("value")));
  }

  [Fact]
  public async Task Pick_Item_RaisesValueChanged()
  {
    var picked = new List<Guid?>();
    var cut = context.Render<CatalogAutocomplete>(p => p
      .Add(c => c.Items, Items)
      .Add(c => c.Label, "Role")
      .Add(c => c.ValueChanged, value => picked.Add(value)));
    var autocomplete = Autocomplete(cut);

    await cut.InvokeAsync(() => autocomplete.Instance.SelectOptionAsync(Artist.Id));

    Assert.Equal<Guid?>([Artist.Id], picked);
  }

  [Fact]
  public void Render_FieldParameters_ArePassedThrough()
  {
    var cut = context.Render<CatalogAutocomplete>(p => p
      .Add(c => c.Items, Items)
      .Add(c => c.Label, "Primary role")
      .Add(c => c.Required, true)
      .Add(c => c.HelperText, "Pick one")
      .Add(c => c.Error, true)
      .Add(c => c.ErrorText, "Role is required"));

    var autocomplete = Autocomplete(cut).Instance;

    Assert.Equal("Primary role", autocomplete.Label);
    Assert.True(autocomplete.Required);
    Assert.Equal("Pick one", autocomplete.HelperText);
    Assert.True(autocomplete.Error);
    Assert.Equal("Role is required", autocomplete.ErrorText);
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

  private IRenderedComponent<CatalogAutocomplete> Render(Guid? value = null)
  {
    return context.Render<CatalogAutocomplete>(p => p
      .Add(c => c.Items, Items)
      .Add(c => c.Label, "Role")
      .Add(c => c.Class, "my-field")
      .Add(c => c.Value, value));
  }

  private static IRenderedComponent<MudAutocomplete<Guid?>> Autocomplete(IRenderedComponent<CatalogAutocomplete> cut)
  {
    return cut.FindComponent<MudAutocomplete<Guid?>>();
  }

  public CatalogAutocompleteTests()
  {
    context.JSInterop.Mode = JSRuntimeMode.Loose;
    context.Services.AddMudServices();
    context.Services.AddLocalization();
  }
}
