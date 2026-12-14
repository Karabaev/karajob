using Bunit;
using Karajob.Application.Catalogs;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Components.Catalogs;
using Karajob.Web.Components.Vacancies;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Vacancies;

public class VacancyPageLocationTests : VacancyWebFixture
{
  [Fact]
  public void Render_NewVacancy_LocationIsClearableAutocompleteWithFlags()
  {
    var cut = Context.Render<VacancyPage>();

    var field = LocationField(cut);

    Assert.True(field.Instance.ShowFlags);
    Assert.Null(field.Instance.Value);
    Assert.True(Autocomplete(field).Instance.Clearable);
  }

  [Fact]
  public async Task Render_VacancyWithLocation_ShowsItsNameAndFlagInTheField()
  {
    var id = await CreateVacancyAsync(SeedData.SerbiaLocationId);

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));

    var field = LocationField(cut);
    Assert.Equal(SeedData.SerbiaLocationId, field.Instance.Value);
    cut.WaitForAssertion(() =>
    {
      Assert.Equal("Serbia", cut.Find(".vacancy-location input").GetAttribute("value"));
      Assert.Equal("https://flagcdn.com/rs.svg", field.Find("img").GetAttribute("src"));
    });
  }

  [Fact]
  public async Task OpenMenu_Locations_ListsEachWithFlagAndNoNotSelectedEntry()
  {
    var popovers = Context.Render<MudPopoverProvider>();
    var cut = Context.Render<VacancyPage>();
    var autocomplete = Autocomplete(LocationField(cut));
    var locations = await Catalogs.ListAsync(CatalogKind.Location);

    await cut.InvokeAsync(() => autocomplete.Instance.OpenMenuAsync());

    popovers.WaitForAssertion(() =>
    {
      var items = popovers.FindAll(".mud-popover-open .mud-list-item");
      Assert.Equal(locations.Count, items.Count);
      Assert.DoesNotContain(items, i => i.TextContent.Contains("none"));
      Assert.Equal(
        locations.Select(l => $"https://flagcdn.com/{l.Code}.svg").Order(),
        items.Select(i => i.QuerySelector("img")?.GetAttribute("src")).Order());
    });
  }

  [Fact]
  public async Task SearchFunc_PartOfName_ReturnsOnlyMatchingLocation()
  {
    var cut = Context.Render<VacancyPage>();
    var autocomplete = Autocomplete(LocationField(cut));

    var found = await autocomplete.Instance.SearchFunc!("serb", CancellationToken.None)!;

    Assert.Equal<Guid?>([SeedData.SerbiaLocationId], found);
  }

  [Fact]
  public async Task Save_PickedLocation_StoresIt()
  {
    var id = await CreateVacancyAsync(null);
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));
    var autocomplete = Autocomplete(LocationField(cut));
    await cut.InvokeAsync(() => autocomplete.Instance.SelectOptionAsync(SeedData.UsaLocationId));

    cut.Find(".vacancy-save").Click();

    await cut.WaitForAssertionAsync(async () => Assert.Equal(SeedData.UsaLocationId, (await Vacancies.FindAsync(id))!.LocationId));
  }

  [Fact]
  public async Task Save_ClearedLocation_RemovesIt()
  {
    var id = await CreateVacancyAsync(SeedData.SerbiaLocationId);
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));
    var autocomplete = Autocomplete(LocationField(cut));
    await cut.InvokeAsync(() => autocomplete.Instance.ClearAsync());

    cut.Find(".vacancy-save").Click();

    await cut.WaitForAssertionAsync(async () => Assert.Null((await Vacancies.FindAsync(id))!.LocationId));
  }

  private async Task<Guid> CreateVacancyAsync(Guid? locationId)
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { LocationId = locationId });
    return created.Id;
  }

  private static IRenderedComponent<CatalogAutocomplete> LocationField(IRenderedComponent<VacancyPage> cut)
  {
    cut.WaitForElement(".vacancy-location");
    return Assert.Single(cut.FindComponents<CatalogAutocomplete>(), c => c.Instance.Class?.Contains("vacancy-location") == true);
  }

  private static IRenderedComponent<MudAutocomplete<Guid?>> Autocomplete(IRenderedComponent<CatalogAutocomplete> field)
  {
    return field.FindComponent<MudAutocomplete<Guid?>>();
  }
}
