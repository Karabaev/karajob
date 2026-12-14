using Bunit;
using Karajob.Application.Catalogs;
using Karajob.Application.Goals;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Web.Components.Settings;
using Karajob.Web.Components.Catalogs;
using MudBlazor;
using SettingsPage = Karajob.Web.Components.Pages.Settings;

namespace Karajob.Tests.Web.Components.Pages;

public class SettingsPageTests : SettingsWebFixture
{
  [Fact]
  public void Render_DefaultGoal_ShowsDefaultThresholds()
  {
    var cut = Context.Render<SettingsPage>();

    cut.WaitForAssertion(() =>
    {
      Assert.Equal(10, Numeric<int>(cut, "settings-weekly-target").Instance.Value);
      Assert.Equal(10, Numeric<int>(cut, "settings-market-threshold").Instance.Value);
      Assert.Equal(3m, Numeric<decimal>(cut, "settings-conversion-threshold").Instance.Value);
      Assert.Equal(30, Numeric<int>(cut, "settings-min-sample").Instance.Value);
      Assert.Equal(14, Numeric<int>(cut, "settings-maturation-days").Instance.Value);
    });
  }

  [Fact]
  public async Task Render_StoredGoal_ShowsStoredValues()
  {
    await Service.UpdateAsync(new SearchGoalInput(
      SeedData.UnrealDeveloperRoleId,
      [SeedData.EuLocationId, SeedData.SerbiaLocationId],
      [],
      [],
      "Gamedev",
      "Remote",
      17,
      new DateOnly(2027, 3, 1),
      6000,
      "EUR",
      22,
      45,
      60,
      21,
      3));

    var cut = Context.Render<SettingsPage>();

    cut.WaitForAssertion(() =>
    {
      Assert.Equal<Guid?>(SeedData.UnrealDeveloperRoleId, RoleSelect(cut).Instance.Value);
      Assert.Equal(
        new[] { SeedData.EuLocationId, SeedData.SerbiaLocationId }.Order(),
        LocationsField(cut).Instance.Values.Order());
      Assert.Equal("Gamedev", Text(cut, "settings-industries").Instance.Value);
      Assert.Equal("Remote", Text(cut, "settings-must-have").Instance.Value);
      Assert.Equal(17, Numeric<int>(cut, "settings-weekly-target").Instance.Value);
      Assert.Equal(new DateTime(2027, 3, 1), DeadlinePicker(cut).Instance.Date);
      Assert.Equal(6000L, Numeric<long?>(cut, "settings-income").Instance.Value);
      Assert.Equal("EUR", CurrencySelect(cut).Instance.Value);
      Assert.Equal(22, Numeric<int>(cut, "settings-market-threshold").Instance.Value);
      Assert.Equal(4.5m, Numeric<decimal>(cut, "settings-conversion-threshold").Instance.Value);
      Assert.Equal(60, Numeric<int>(cut, "settings-min-sample").Instance.Value);
      Assert.Equal(21, Numeric<int>(cut, "settings-maturation-days").Instance.Value);
    });
  }

  [Fact]
  public async Task Save_ChangedNumbers_PersistsWeeklyTargetAndConversionAsPermille()
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-weekly-target");
    await SetNumericAsync<int>(cut, "settings-weekly-target", 15);
    await SetNumericAsync<decimal>(cut, "settings-conversion-threshold", 4.5m);

    cut.Find(".settings-save").Click();

    var saved = await WaitForGoalAsync(g => g.WeeklyApplicationTarget == 15);
    Assert.Equal(45, saved.ConversionThresholdPermille);
    Assert.Equal(10, saved.MarketThresholdPerWeek);
    Assert.Equal(30, saved.MinSampleSize);
    Assert.Equal(14, saved.MaturationDays);
  }

  [Fact]
  public async Task Save_AllFieldsChanged_PersistsEveryField()
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-role");
    await cut.InvokeAsync(() => RoleSelect(cut).Instance.ValueChanged.InvokeAsync(SeedData.UnityDeveloperRoleId));
    await cut.InvokeAsync(() => LocationsField(cut).Instance.ValuesChanged.InvokeAsync([SeedData.EuLocationId, SeedData.UsaLocationId]));
    await SetTextAsync(cut, "settings-industries", " Gamedev ");
    await SetTextAsync(cut, "settings-must-have", "Remote");
    await SetNumericAsync<int>(cut, "settings-weekly-target", 12);
    await cut.InvokeAsync(() => DeadlinePicker(cut).Instance.DateChanged.InvokeAsync(new DateTime(2027, 2, 1)));
    await SetNumericAsync<long?>(cut, "settings-income", 5000);
    await SelectCurrencyAsync(cut, "USD");
    await SetNumericAsync<int>(cut, "settings-market-threshold", 25);
    await SetNumericAsync<decimal>(cut, "settings-conversion-threshold", 5m);
    await SetNumericAsync<int>(cut, "settings-min-sample", 40);
    await SetNumericAsync<int>(cut, "settings-maturation-days", 30);

    cut.Find(".settings-save").Click();

    var saved = await WaitForGoalAsync(g => g.WeeklyApplicationTarget == 12);
    Assert.Equal(SeedData.UnityDeveloperRoleId, saved.RoleId);
    Assert.Equal(new[] { SeedData.EuLocationId, SeedData.UsaLocationId }.Order(), saved.LocationIds.Order());
    Assert.Equal("Gamedev", saved.Industries);
    Assert.Equal("Remote", saved.MustHave);
    Assert.Equal(new DateOnly(2027, 2, 1), saved.Deadline);
    Assert.Equal(5000, saved.DesiredMonthlyIncome);
    Assert.Equal("USD", saved.IncomeCurrency);
    Assert.Equal(25, saved.MarketThresholdPerWeek);
    Assert.Equal(50, saved.ConversionThresholdPermille);
    Assert.Equal(40, saved.MinSampleSize);
    Assert.Equal(30, saved.MaturationDays);
  }

  [Fact]
  public void Render_DefaultGoal_ShowsPlatformsMultiSelectWithLabelAndNoSelection()
  {
    var cut = Context.Render<SettingsPage>();

    cut.WaitForAssertion(() =>
    {
      var select = PlatformsSelect(cut).Instance;
      Assert.True(select.MultiSelection);
      Assert.Equal("Platforms", select.Label);
      Assert.Empty(select.SelectedValues!);
    });
  }

  [Fact]
  public async Task Render_StoredGoalWithPlatforms_ShowsStoredPlatforms()
  {
    var goal = await Service.GetAsync();
    await Service.UpdateAsync(new SearchGoalInput(
      goal.RoleId,
      goal.LocationIds,
      [SeedData.ConsolesPlatformId, SeedData.PcPlatformId],
      goal.EngineIds,
      goal.Industries,
      goal.MustHave,
      goal.WeeklyApplicationTarget,
      goal.Deadline,
      goal.DesiredMonthlyIncome,
      goal.IncomeCurrency,
      goal.MarketThresholdPerWeek,
      goal.ConversionThresholdPermille,
      goal.MinSampleSize,
      goal.MaturationDays,
      goal.WellBeingThreshold));

    var cut = Context.Render<SettingsPage>();

    cut.WaitForAssertion(() => Assert.Equal(
      new[] { SeedData.ConsolesPlatformId, SeedData.PcPlatformId }.Order(),
      PlatformsSelect(cut).Instance.SelectedValues!.Order()));
  }

  [Fact]
  public async Task Save_PlatformsSelected_PersistsPlatforms()
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-role");
    await cut.InvokeAsync(() => PlatformsSelect(cut).Instance.SelectedValuesChanged.InvokeAsync([SeedData.VrPlatformId, SeedData.WebPlatformId]));

    cut.Find(".settings-save").Click();

    var saved = await WaitForGoalAsync(g => g.PlatformIds.Count == 2);
    Assert.Equal(new[] { SeedData.VrPlatformId, SeedData.WebPlatformId }.Order(), saved.PlatformIds.Order());
  }

  [Fact]
  public void Render_DefaultGoal_ShowsCurrencySelectWithCatalogCodesAndNoSelection()
  {
    var cut = Context.Render<SettingsPage>();

    cut.WaitForAssertion(() =>
    {
      var select = CurrencySelect(cut);
      Assert.False(select.Instance.MultiSelection);
      Assert.Equal("Currency", select.Instance.Label);
      Assert.Null(select.Instance.Value);
      var items = select.FindComponents<MudSelectItem<string>>().Select(i => i.Instance.Value).ToList();
      Assert.Equal(["EUR", "RUB", "USD"], items.Order(StringComparer.Ordinal));
    });
  }

  [Fact]
  public async Task Render_CurrencyAddedToCatalog_IsListedInCurrencySelect()
  {
    await Catalogs.CreateAsync(CatalogKind.Currency, new CatalogInput("Фунт стерлингов", "GBP"));

    var cut = Context.Render<SettingsPage>();

    cut.WaitForAssertion(() => Assert.Contains(
      CurrencySelect(cut).FindComponents<MudSelectItem<string>>(),
      i => i.Instance.Value == "GBP"));
  }

  [Fact]
  public async Task Save_CurrencyChosenFromSelect_PersistsCode()
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-income");
    await SetNumericAsync<long?>(cut, "settings-income", 4000);
    await SelectCurrencyAsync(cut, "EUR");

    cut.Find(".settings-save").Click();

    var saved = await WaitForGoalAsync(g => g.DesiredMonthlyIncome == 4000);
    Assert.Equal("EUR", saved.IncomeCurrency);
  }

  [Fact]
  public void Render_DefaultGoal_ShowsEnginesMultiSelectWithLabelAndNoSelection()
  {
    var cut = Context.Render<SettingsPage>();

    cut.WaitForAssertion(() =>
    {
      var select = EnginesSelect(cut).Instance;
      Assert.True(select.MultiSelection);
      Assert.Equal("Engines", select.Label);
      Assert.Empty(select.SelectedValues!);
    });
  }

  [Fact]
  public async Task Render_StoredGoalWithEngines_ShowsStoredEngines()
  {
    var goal = await Service.GetAsync();
    await Service.UpdateAsync(new SearchGoalInput(
      goal.RoleId,
      goal.LocationIds,
      goal.PlatformIds,
      [SeedData.GodotEngineId, SeedData.UnityEngineId],
      goal.Industries,
      goal.MustHave,
      goal.WeeklyApplicationTarget,
      goal.Deadline,
      goal.DesiredMonthlyIncome,
      goal.IncomeCurrency,
      goal.MarketThresholdPerWeek,
      goal.ConversionThresholdPermille,
      goal.MinSampleSize,
      goal.MaturationDays,
      goal.WellBeingThreshold));

    var cut = Context.Render<SettingsPage>();

    cut.WaitForAssertion(() => Assert.Equal(
      new[] { SeedData.GodotEngineId, SeedData.UnityEngineId }.Order(),
      EnginesSelect(cut).Instance.SelectedValues!.Order()));
  }

  [Fact]
  public async Task Save_EnginesSelected_PersistsEngines()
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-role");
    await cut.InvokeAsync(() => EnginesSelect(cut).Instance.SelectedValuesChanged.InvokeAsync([SeedData.DefoldEngineId, SeedData.UnrealEngineId]));

    cut.Find(".settings-save").Click();

    var saved = await WaitForGoalAsync(g => g.EngineIds.Count == 2);
    Assert.Equal(new[] { SeedData.DefoldEngineId, SeedData.UnrealEngineId }.Order(), saved.EngineIds.Order());
  }

  [Fact]
  public async Task Save_MinSampleZero_DoesNotSaveAndMarksFieldInvalid()
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-min-sample");
    await SetNumericAsync<int>(cut, "settings-weekly-target", 15);
    await SetNumericAsync<int>(cut, "settings-min-sample", 0);

    cut.Find(".settings-save").Click();

    cut.WaitForAssertion(() => Assert.True(Numeric<int>(cut, "settings-min-sample").Instance.Error));
    var stored = await Service.GetAsync();
    Assert.Equal(10, stored.WeeklyApplicationTarget);
    Assert.Equal(30, stored.MinSampleSize);
  }

  [Fact]
  public async Task Save_IncomeWithoutCurrency_DoesNotSave()
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-income");
    await SetNumericAsync<long?>(cut, "settings-income", 5000);

    cut.Find(".settings-save").Click();

    cut.WaitForAssertion(() => Assert.True(CurrencySelect(cut).Instance.Error));
    Assert.Null((await Service.GetAsync()).DesiredMonthlyIncome);
  }

  [Fact]
  public async Task Save_CurrencyWithoutIncome_DoesNotSaveAndMarksIncomeInvalid()
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-currency");
    await SetNumericAsync<int>(cut, "settings-weekly-target", 15);
    await SelectCurrencyAsync(cut, "EUR");

    cut.Find(".settings-save").Click();

    cut.WaitForAssertion(() => Assert.True(Numeric<long?>(cut, "settings-income").Instance.Error));
    Assert.Equal("EUR", CurrencySelect(cut).Instance.Value);
    var stored = await Service.GetAsync();
    Assert.Equal(10, stored.WeeklyApplicationTarget);
    Assert.Null(stored.IncomeCurrency);
  }

  [Fact]
  public async Task Save_HugeConversionPercent_ShowsValidationErrorInsteadOfCrashing()
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-conversion-threshold");
    await SetNumericAsync<decimal>(cut, "settings-conversion-threshold", 300_000_000m);

    cut.Find(".settings-save").Click();

    cut.WaitForAssertion(() => Assert.True(Numeric<decimal>(cut, "settings-conversion-threshold").Instance.Error));
    Assert.Equal(30, (await Service.GetAsync()).ConversionThresholdPermille);
  }

  private async Task<SearchGoalDetails> WaitForGoalAsync(Func<SearchGoalDetails, bool> predicate)
  {
    var deadline = DateTime.UtcNow.AddSeconds(5);
    var details = await Service.GetAsync();
    while (DateTime.UtcNow < deadline && !predicate(details))
    {
      await Task.Delay(50);
      details = await Service.GetAsync();
    }

    Assert.True(predicate(details), "Settings were not persisted in time.");
    return details;
  }

  private static async Task SetNumericAsync<T>(IRenderedComponent<SettingsPage> cut, string cssClass, T value)
  {
    var field = Numeric<T>(cut, cssClass);
    await cut.InvokeAsync(() => field.Instance.ValueChanged.InvokeAsync(value));
  }

  private static async Task SetTextAsync(IRenderedComponent<SettingsPage> cut, string cssClass, string value)
  {
    var field = Text(cut, cssClass);
    await cut.InvokeAsync(() => field.Instance.ValueChanged.InvokeAsync(value));
  }

  private static IRenderedComponent<MudNumericField<T>> Numeric<T>(IRenderedComponent<SettingsPage> cut, string cssClass)
  {
    return cut.FindComponents<MudNumericField<T>>().Single(c => c.Instance.Class?.Contains(cssClass) == true);
  }

  private static IRenderedComponent<MudTextField<string>> Text(IRenderedComponent<SettingsPage> cut, string cssClass)
  {
    return cut.FindComponents<MudTextField<string>>().Single(c => c.Instance.Class?.Contains(cssClass) == true);
  }

  private static async Task SelectCurrencyAsync(IRenderedComponent<SettingsPage> cut, string code)
  {
    await cut.InvokeAsync(() => CurrencySelect(cut).Instance.ValueChanged.InvokeAsync(code));
  }

  [Fact]
  public async Task Render_GoalLocations_ShowsAChipWithFlagPerLocation()
  {
    await Service.UpdateAsync(new SearchGoalInput(
      null,
      [SeedData.EuLocationId],
      [],
      [],
      null,
      null,
      10,
      null,
      null,
      null,
      10,
      30,
      30,
      14,
      3));
    var cut = Context.Render<SettingsPage>();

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
  public async Task Save_GoalLocationPickedAndChipRemoved_PersistsTheRest()
  {
    await Service.UpdateAsync(new SearchGoalInput(
      null,
      [SeedData.EuLocationId],
      [],
      [],
      null,
      null,
      10,
      null,
      null,
      null,
      10,
      30,
      30,
      14,
      3));
    var cut = Context.Render<SettingsPage>();

    cut.WaitForAssertion(() => Assert.Single(LocationsField(cut).FindComponents<MudChip<Guid>>()));
    var input = LocationsField(cut).FindComponent<MudAutocomplete<Guid?>>();
    await cut.InvokeAsync(() => input.Instance.SelectOptionAsync(SeedData.SerbiaLocationId));
    cut.WaitForAssertion(() => Assert.Equal(2, LocationsField(cut).FindComponents<MudChip<Guid>>().Count));

    var eu = LocationsField(cut).FindComponents<MudChip<Guid>>().Single(c => c.Markup.Contains("EU"));
    eu.Find(".mud-chip-close-button").Click();
    cut.WaitForAssertion(() => Assert.Equal([SeedData.SerbiaLocationId], LocationsField(cut).Instance.Values));
    cut.Find(".settings-save").Click();

    await WaitForGoalAsync(g => g.LocationIds.SequenceEqual([SeedData.SerbiaLocationId]));
  }

  private static IRenderedComponent<MudSelect<string>> CurrencySelect(IRenderedComponent<SettingsPage> cut)
  {
    return cut.FindComponents<MudSelect<string>>().Single(c => c.Instance.Class?.Contains("settings-currency") == true);
  }

  private static IRenderedComponent<MudSelect<Guid>> EnginesSelect(IRenderedComponent<SettingsPage> cut)
  {
    return cut.FindComponents<MudSelect<Guid>>().Single(c => c.Instance.Class?.Contains("settings-engines") == true);
  }

  private static IRenderedComponent<MudSelect<Guid?>> RoleSelect(IRenderedComponent<SettingsPage> cut)
  {
    return cut.FindComponents<MudSelect<Guid?>>().Single(c => c.Instance.Class?.Contains("settings-role") == true);
  }

  private static IRenderedComponent<MudSelect<Guid>> PlatformsSelect(IRenderedComponent<SettingsPage> cut)
  {
    return cut.FindComponents<MudSelect<Guid>>().Single(c => c.Instance.Class?.Contains("settings-platforms") == true);
  }

  private static IRenderedComponent<CatalogMultiAutocomplete> LocationsField(IRenderedComponent<SettingsPage> cut)
  {
    return Assert.Single(cut.FindComponents<CatalogMultiAutocomplete>(), c => c.Instance.Class?.Contains("settings-locations") == true);
  }

  private static IRenderedComponent<MudDatePicker> DeadlinePicker(IRenderedComponent<SettingsPage> cut)
  {
    return cut.FindComponents<MudDatePicker>().Single(c => c.Instance.Class?.Contains("settings-deadline") == true);
  }
}
