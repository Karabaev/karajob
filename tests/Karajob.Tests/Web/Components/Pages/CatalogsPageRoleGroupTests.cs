using AngleSharp.Dom;
using Bunit;
using Karajob.Application.Catalogs;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Web.Components.Catalogs;
using Karajob.Web.Components.Catalogs;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Pages;

public class CatalogsPageRoleGroupTests : CatalogWebFixture
{
  [Fact]
  public async Task Render_Roles_ShowsGroupValuePerRow()
  {
    await Service.UpdateRoleAsync(SeedData.UnityDeveloperRoleId, "Unity Developer", "Gameplay");

    var cut = RenderList(CatalogKind.Role);

    cut.WaitForAssertion(() =>
    {
      Assert.Equal("Gameplay", GroupValue(cut, "Unity Developer"));
      Assert.Equal("", GroupValue(cut, "Unreal Developer"));
    });
  }

  [Theory]
  [InlineData(CatalogKind.Location)]
  [InlineData(CatalogKind.Platform)]
  [InlineData(CatalogKind.Engine)]
  public void Render_OtherKind_HasNoGroupValue(CatalogKind kind)
  {
    var cut = RenderList(kind);

    cut.WaitForElement(".catalog-row");

    Assert.Empty(cut.FindAll(".catalog-group-value"));
  }

  [Fact]
  public async Task EditRole_WithGroup_PrefillsGroupInput()
  {
    await Service.UpdateRoleAsync(SeedData.UnityDeveloperRoleId, "Unity Developer", "Gameplay");

    var (provider, _) = await OpenEditAsync(CatalogKind.Role, "Unity Developer");

    provider.WaitForAssertion(() => Assert.Equal("Gameplay", provider.Find(".catalog-group input").GetAttribute("value")));
  }

  [Fact]
  public async Task EditRole_GroupInput_AcceptsFreeText()
  {
    var (provider, _) = await OpenEditAsync(CatalogKind.Role, "Unity Developer");

    provider.WaitForElement(".mud-dialog input");

    Assert.True(GroupAutocomplete(provider).Instance.CoerceValue);
  }

  [Fact]
  public async Task EditRole_NewGroupAndSave_PersistsItAndShowsItInTheRow()
  {
    var (provider, cut) = await OpenEditAsync(CatalogKind.Role, "Unity Developer");
    provider.WaitForElement(".catalog-group input");

    var group = GroupAutocomplete(provider);
    await provider.InvokeAsync(() => group.Instance.ValueChanged.InvokeAsync("Gameplay"));
    provider.FindAll("button").Single(b => b.TextContent.Trim() == "Save").Click();

    cut.WaitForAssertion(() => Assert.Equal("Gameplay", GroupValue(cut, "Unity Developer")));
    var item = (await Service.ListAsync(CatalogKind.Role)).Single(i => i.Id == SeedData.UnityDeveloperRoleId);
    Assert.Equal("Gameplay", item.Group);
  }

  [Theory]
  [InlineData(CatalogKind.Location, "Serbia")]
  [InlineData(CatalogKind.Platform, "PC")]
  public async Task Rename_OtherKind_HasNoGroupInput(CatalogKind kind, string name)
  {
    var (provider, _) = await OpenEditAsync(kind, name);

    provider.WaitForElement(".mud-dialog input");

    Assert.Empty(provider.FindAll(".catalog-group"));
  }

  private static IRenderedComponent<MudAutocomplete<string>> GroupAutocomplete(IRenderedComponent<MudDialogProvider> provider)
  {
    return provider.FindComponents<MudAutocomplete<string>>()
      .Single(c => c.Instance.Class?.Split(' ').Contains("catalog-group") == true);
  }

  private static string GroupValue(IRenderedComponent<CatalogList> cut, string name)
  {
    var value = Row(cut, name).QuerySelector(".catalog-group-value");
    Assert.NotNull(value);
    return value.TextContent.Trim();
  }

  private static IElement Row(IRenderedComponent<CatalogList> cut, string name)
  {
    return cut.FindAll(".catalog-row").Single(r => r.QuerySelector(".catalog-name")!.TextContent.Trim() == name);
  }

  private IRenderedComponent<CatalogList> RenderList(CatalogKind kind)
  {
    return Context.Render<CatalogList>(p => p.Add(c => c.Kind, kind));
  }

  private async Task<(IRenderedComponent<MudDialogProvider> Provider, IRenderedComponent<CatalogList> List)> OpenEditAsync(
    CatalogKind kind, string name)
  {
    Context.Render<MudPopoverProvider>();
    var provider = Context.Render<MudDialogProvider>();
    var cut = RenderList(kind);
    cut.WaitForAssertion(() => Assert.Contains(name, cut.Markup));
    await cut.InvokeAsync(() => Row(cut, name).QuerySelector(".catalog-rename")!.Click());
    return (provider, cut);
  }
}
