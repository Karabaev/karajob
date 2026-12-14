using AngleSharp.Dom;
using Bunit;
using Karajob.Application.Catalogs;
using Karajob.Application.Resources;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Web.Components.Catalogs;
using Karajob.Web.Components.Catalogs;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Pages;

public class CatalogsPageLocationParentTests : CatalogWebFixture
{
  [Fact]
  public void Render_Locations_HasPartOfColumnWithAValuePerRow()
  {
    var cut = RenderList(CatalogKind.Location);

    cut.WaitForAssertion(() =>
    {
      Assert.Contains(cut.FindAll("th"), h => h.TextContent.Trim() == "Part of");
      Assert.Equal(cut.FindAll(".catalog-row").Count, cut.FindAll(".catalog-row .catalog-parents-value").Count);
    });
  }

  [Fact]
  public async Task Render_LocationWithParents_ShowsTheirNamesSortedAndCommaSeparated()
  {
    var balkans = await Service.CreateAsync(CatalogKind.Location, new CatalogInput("balkans"));
    await Service.UpdateLocationAsync(SeedData.SerbiaLocationId, "Serbia", null, null, [SeedData.EuLocationId, balkans.Id]);

    var cut = RenderList(CatalogKind.Location);

    cut.WaitForAssertion(() =>
    {
      Assert.Equal("balkans, EU", ParentsValue(cut, "Serbia"));
      Assert.Equal("", ParentsValue(cut, "EU"));
    });
  }

  [Theory]
  [InlineData(CatalogKind.Role)]
  [InlineData(CatalogKind.Platform)]
  [InlineData(CatalogKind.Engine)]
  public void Render_OtherKind_HasNoPartOfColumn(CatalogKind kind)
  {
    var cut = RenderList(kind);

    cut.WaitForElement(".catalog-row");

    Assert.DoesNotContain(cut.FindAll("th"), h => h.TextContent.Trim() == "Part of");
    Assert.Empty(cut.FindAll(".catalog-parents-value"));
  }

  [Fact]
  public async Task EditLocation_ParentPicker_OffersOtherLocationsButNotItself()
  {
    var (provider, _) = await OpenEditAsync(CatalogKind.Location, "Serbia");

    provider.WaitForAssertion(() => Assert.NotEmpty(provider.FindAll(".catalog-parents input")));
    var picker = provider.FindComponent<CatalogMultiAutocomplete>();

    provider.WaitForAssertion(() => Assert.Equal(2, picker.Instance.Items.Count(i => i.Id != SeedData.SerbiaLocationId)));
    var search = picker.FindComponent<MudAutocomplete<Guid?>>().Instance.SearchFunc!;
    var found = (await search(null, CancellationToken.None)!).ToList();
    Assert.Equal(
      new Guid?[] { SeedData.EuLocationId, SeedData.UsaLocationId }.Order(),
      found.Order());
  }

  [Fact]
  public async Task EditLocation_WithParents_ShowsThemAsChips()
  {
    await Service.UpdateLocationAsync(SeedData.SerbiaLocationId, "Serbia", null, null, [SeedData.EuLocationId]);

    var (provider, _) = await OpenEditAsync(CatalogKind.Location, "Serbia");

    provider.WaitForAssertion(() => Assert.Equal(
      ["EU"],
      provider.FindAll(".catalog-parent-chip .company-label-text").Select(c => c.TextContent.Trim())));
  }

  [Fact]
  public async Task EditLocation_PickedParentAndSave_PersistsTheWholeSet()
  {
    await Service.UpdateLocationAsync(SeedData.SerbiaLocationId, "Serbia", "Europe/Belgrade", null, [SeedData.EuLocationId]);
    var (provider, cut) = await OpenEditAsync(CatalogKind.Location, "Serbia");

    await PickParentAsync(provider, SeedData.UsaLocationId);
    Save(provider);

    cut.WaitForAssertion(() => Assert.Equal("EU, USA", ParentsValue(cut, "Serbia")));
    var item = (await Service.ListAsync(CatalogKind.Location)).Single(i => i.Id == SeedData.SerbiaLocationId);
    Assert.Equal(new[] { SeedData.EuLocationId, SeedData.UsaLocationId }.Order(), item.ParentIds!.Order());
    Assert.Equal("Europe/Belgrade", item.TimeZoneId);
  }

  [Fact]
  public async Task EditLocation_RemovedParentChipAndSave_PersistsTheRemoval()
  {
    await Service.UpdateLocationAsync(SeedData.SerbiaLocationId, "Serbia", null, null, [SeedData.EuLocationId]);
    var (provider, cut) = await OpenEditAsync(CatalogKind.Location, "Serbia");

    provider.WaitForElement(".catalog-parent-chip .mud-chip-close-button").Click();
    provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".catalog-parent-chip")));
    Save(provider);

    cut.WaitForAssertion(() => Assert.Equal("", ParentsValue(cut, "Serbia")));
    var item = (await Service.ListAsync(CatalogKind.Location)).Single(i => i.Id == SeedData.SerbiaLocationId);
    Assert.Empty(item.ParentIds!);
  }

  [Fact]
  public async Task EditLocation_PickedChildAsParent_ShowsCycleErrorAndStaysOpen()
  {
    await Service.UpdateLocationAsync(SeedData.SerbiaLocationId, "Serbia", null, null, [SeedData.EuLocationId]);
    var message = TestLocalizer.For<CatalogMessages>()["Error.LocationCycle"];
    var (provider, _) = await OpenEditAsync(CatalogKind.Location, "EU");

    await PickParentAsync(provider, SeedData.SerbiaLocationId);
    Save(provider);

    Assert.False(message.ResourceNotFound, "Missing resource Error.LocationCycle");
    provider.WaitForAssertion(() => Assert.Contains(message.Value, provider.Find(".mud-dialog").TextContent));
    var item = (await Service.ListAsync(CatalogKind.Location)).Single(i => i.Id == SeedData.EuLocationId);
    Assert.Empty(item.ParentIds!);
  }

  [Theory]
  [InlineData(CatalogKind.Role, "Unity Developer")]
  [InlineData(CatalogKind.Platform, "PC")]
  public async Task Rename_OtherKind_HasNoParentPicker(CatalogKind kind, string name)
  {
    var (provider, _) = await OpenEditAsync(kind, name);

    provider.WaitForElement(".mud-dialog input");

    Assert.Empty(provider.FindComponents<CatalogMultiAutocomplete>());
    Assert.Empty(provider.FindAll(".catalog-parents"));
  }

  private static string ParentsValue(IRenderedComponent<CatalogList> cut, string name)
  {
    return Row(cut, name).QuerySelector(".catalog-parents-value")!.TextContent.Trim();
  }

  private static IElement Row(IRenderedComponent<CatalogList> cut, string name)
  {
    return cut.FindAll(".catalog-row").Single(r => r.QuerySelector(".catalog-name")!.TextContent.Trim() == name);
  }

  private static async Task PickParentAsync(IRenderedComponent<MudDialogProvider> provider, Guid id)
  {
    provider.WaitForElement(".catalog-parents input");
    var picker = provider.FindComponent<CatalogMultiAutocomplete>();
    var autocomplete = picker.FindComponent<MudAutocomplete<Guid?>>();
    await provider.InvokeAsync(() => autocomplete.Instance.SelectOptionAsync(id));
  }

  private static void Save(IRenderedComponent<MudDialogProvider> provider)
  {
    provider.FindAll("button").Single(b => b.TextContent.Trim() == "Save").Click();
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
