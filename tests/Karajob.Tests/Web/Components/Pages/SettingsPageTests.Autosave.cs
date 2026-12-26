using Bunit;
using Karajob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using SettingsPage = Karajob.Web.Components.Pages.Settings;

namespace Karajob.Tests.Web.Components.Pages;

public partial class SettingsPageTests
{
  [Fact]
  public void Render_DefaultGoal_HasNoSaveButtonSavedCaptionOrIncomeHint()
  {
    var cut = RenderSettings();

    Assert.Empty(cut.FindAll(".settings-save"));
    Assert.Empty(cut.FindAll(".settings-saved"));
    Assert.Empty(cut.FindAll(".settings-income-hint"));
  }

  [Fact]
  public async Task Edit_Field_ShowsSavedCaptionWithoutSnackbar()
  {
    var cut = RenderSettings();

    await SetNumericAsync<int>(cut, "settings-weekly-target", 15);

    await WaitForGoalAsync(g => g.WeeklyApplicationTarget == 15);
    cut.WaitForAssertion(() => Assert.Equal("Saved", cut.Find(".settings-saved").TextContent.Trim()));
    Assert.Empty(Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
  }

  [Fact]
  public async Task Edit_RoleCleared_StoresNoRole()
  {
    var cut = RenderSettings();
    await cut.InvokeAsync(() => RoleField(cut).Instance.ValueChanged.InvokeAsync(SeedData.UnityDeveloperRoleId));
    await WaitForGoalAsync(g => g.RoleId == SeedData.UnityDeveloperRoleId);

    await cut.InvokeAsync(() => RoleField(cut).Instance.ValueChanged.InvokeAsync(null));

    await WaitForGoalAsync(g => g.RoleId is null);
  }

  [Theory]
  [InlineData("settings-industries")]
  [InlineData("settings-must-have")]
  public async Task Input_TextFieldWithoutSave_StoresNothing(string cssClass)
  {
    var cut = RenderSettings();
    TypeInCommitField(cut, cssClass, "Draft text");

    await SetNumericAsync<int>(cut, "settings-weekly-target", 15);

    var saved = await WaitForGoalAsync(g => g.WeeklyApplicationTarget == 15);
    Assert.Null(saved.Industries);
    Assert.Null(saved.MustHave);
  }

  [Fact]
  public void Render_MustHave_ShowsHelperText()
  {
    var cut = RenderSettings();

    Assert.Equal("What makes a vacancy a no-go", cut.Find(".settings-must-have .commit-field-helper").TextContent.Trim());
  }

  [Fact]
  public async Task Edit_ValuesChangedElsewhereAfterOpening_AreKept()
  {
    var cut = RenderSettings();
    await Context.Renderer.Dispatcher.InvokeAsync(async () =>
    {
      await using var db = Database.CreateContext(SeedData.OwnerId);
      var goal = await db.SearchGoals.SingleAsync();
      goal.MarketThresholdPerWeek = 25;
      goal.MustHave = "Changed elsewhere";
      await db.SaveChangesAsync();
    });

    await SetNumericAsync<int>(cut, "settings-weekly-target", 15);

    var saved = await WaitForGoalAsync(g => g.WeeklyApplicationTarget == 15);
    Assert.Equal(25, saved.MarketThresholdPerWeek);
    Assert.Equal("Changed elsewhere", saved.MustHave);
  }

  [Fact]
  public async Task Edit_MinSampleZero_DoesNotSaveAndMarksFieldInvalid()
  {
    var cut = RenderSettings();

    await SetNumericAsync<int>(cut, "settings-min-sample", 0);

    cut.WaitForAssertion(() => Assert.True(Numeric<int>(cut, "settings-min-sample").Instance.Error));
    Assert.Equal(0, Numeric<int>(cut, "settings-min-sample").Instance.Value);
    Assert.Equal(30, (await ReadGoalAsync()).MinSampleSize);
  }

  // Leaving a field runs MudBlazor's own validation, which must not drop the error the page has set.
  [Theory]
  [InlineData("settings-min-sample", "0")]
  [InlineData("settings-maturation-days", "500")]
  public void Type_InvalidNumberAndLeaveField_KeepsTheErrorShown(string cssClass, string value)
  {
    var cut = RenderSettings();
    var input = $".{cssClass} input";
    cut.Find(input).Change(value);
    cut.Find(input).Blur();

    cut.WaitForElement($".{cssClass} .mud-input-error");
    Assert.Equal(value, cut.Find(input).GetAttribute("value"));
  }

  [Fact]
  public async Task Edit_OtherFieldWhileOneIsInvalid_SavesItAndKeepsTheError()
  {
    var cut = RenderSettings();
    await SetNumericAsync<int>(cut, "settings-min-sample", 0);
    cut.WaitForAssertion(() => Assert.True(Numeric<int>(cut, "settings-min-sample").Instance.Error));

    await SetNumericAsync<int>(cut, "settings-weekly-target", 15);

    var saved = await WaitForGoalAsync(g => g.WeeklyApplicationTarget == 15);
    Assert.Equal(30, saved.MinSampleSize);
    cut.WaitForAssertion(() =>
    {
      Assert.True(Numeric<int>(cut, "settings-min-sample").Instance.Error);
      Assert.Equal(0, Numeric<int>(cut, "settings-min-sample").Instance.Value);
      Assert.False(Numeric<int>(cut, "settings-weekly-target").Instance.Error);
    });
  }

  [Fact]
  public async Task Edit_HugeConversionPercent_ShowsValidationErrorInsteadOfCrashing()
  {
    var cut = RenderSettings();

    await SetNumericAsync<decimal>(cut, "settings-conversion-threshold", 300_000_000m);

    cut.WaitForAssertion(() => Assert.True(Numeric<decimal>(cut, "settings-conversion-threshold").Instance.Error));
    Assert.Equal(30, (await ReadGoalAsync()).ConversionThresholdPermille);
  }

  [Fact]
  public async Task Edit_ConversionPercentWithExtraDecimals_ShowsStoredRounding()
  {
    var cut = RenderSettings();

    await SetNumericAsync<decimal>(cut, "settings-conversion-threshold", 4.56m);

    await WaitForGoalAsync(g => g.ConversionThresholdPermille == 46);
    cut.WaitForAssertion(() => Assert.Equal(4.6m, Numeric<decimal>(cut, "settings-conversion-threshold").Instance.Value));
  }

  [Fact]
  public async Task Type_ConversionPercentRoundingToTheStoredValue_ShowsStoredValue()
  {
    var cut = RenderSettings();

    cut.Find(".settings-conversion-threshold input").Change("3.04");

    cut.WaitForElement(".settings-saved");
    Assert.Equal(30, (await ReadGoalAsync()).ConversionThresholdPermille);
    cut.WaitForAssertion(() => Assert.Equal(3m, decimal.Parse(
      cut.Find(".settings-conversion-threshold input").GetAttribute("value")!, System.Globalization.CultureInfo.InvariantCulture)));
  }

  [Theory]
  [InlineData(5000L, null)]
  [InlineData(null, "EUR")]
  public async Task Edit_OnlyOneOfIncomeAndCurrency_ShowsHintAndStoresNeitherWhileOtherFieldsSave(long? income, string? currency)
  {
    var cut = RenderSettings();
    await SetNumericAsync<int>(cut, "settings-weekly-target", 12);
    cut.WaitForElement(".settings-saved");

    if (income is not null)
    {
      await SetNumericAsync<long?>(cut, "settings-income", income);
    }
    else
    {
      await SelectCurrencyAsync(cut, currency);
    }

    cut.WaitForElement(".settings-income-hint");
    Assert.Empty(cut.FindAll(".settings-saved"));
    await SetNumericAsync<int>(cut, "settings-weekly-target", 15);

    var saved = await WaitForGoalAsync(g => g.WeeklyApplicationTarget == 15);
    Assert.Null(saved.DesiredMonthlyIncome);
    Assert.Null(saved.IncomeCurrency);
    cut.WaitForAssertion(() =>
    {
      Assert.NotNull(cut.Find(".settings-income-hint"));
      Assert.Empty(cut.FindAll(".settings-saved"));
      Assert.False(Numeric<long?>(cut, "settings-income").Instance.Error);
      Assert.False(CurrencySelect(cut).Instance.Error);
      Assert.Equal(income, Numeric<long?>(cut, "settings-income").Instance.Value);
      Assert.Equal(currency, CurrencySelect(cut).Instance.Value);
    });
  }

  [Fact]
  public async Task Edit_SecondOfIncomeAndCurrency_StoresBothAndRemovesHint()
  {
    var cut = RenderSettings();
    await SelectCurrencyAsync(cut, "EUR");
    cut.WaitForElement(".settings-income-hint");

    await SetNumericAsync<long?>(cut, "settings-income", 5000);

    var saved = await WaitForGoalAsync(g => g.DesiredMonthlyIncome == 5000);
    Assert.Equal("EUR", saved.IncomeCurrency);
    cut.WaitForAssertion(() =>
    {
      Assert.Empty(cut.FindAll(".settings-income-hint"));
      Assert.NotNull(cut.Find(".settings-saved"));
    });
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task Edit_OneSideOfStoredPairCleared_KeepsStoredPairAndShowsHint(bool clearIncome)
  {
    var cut = await RenderWithStoredIncomeAsync();

    if (clearIncome)
    {
      await SetNumericAsync<long?>(cut, "settings-income", null);
    }
    else
    {
      await SelectCurrencyAsync(cut, null);
    }

    cut.WaitForElement(".settings-income-hint");
    var stored = await ReadGoalAsync();
    Assert.Equal(5000, stored.DesiredMonthlyIncome);
    Assert.Equal("EUR", stored.IncomeCurrency);
  }

  [Fact]
  public async Task Edit_BothSidesOfStoredPairCleared_StoresNeither()
  {
    var cut = await RenderWithStoredIncomeAsync();
    await SetNumericAsync<long?>(cut, "settings-income", null);

    await SelectCurrencyAsync(cut, null);

    await WaitForGoalAsync(g => g.DesiredMonthlyIncome is null && g.IncomeCurrency is null);
    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".settings-income-hint")));
  }

  [Theory]
  [InlineData(0L)]
  [InlineData(-100L)]
  public async Task Edit_NotPositiveIncomeWithCurrency_MarksIncomeInvalidAndStoresNothing(long income)
  {
    var cut = RenderSettings();
    await SelectCurrencyAsync(cut, "EUR");

    await SetNumericAsync<long?>(cut, "settings-income", income);

    cut.WaitForAssertion(() => Assert.True(Numeric<long?>(cut, "settings-income").Instance.Error));
    Assert.Equal(income, Numeric<long?>(cut, "settings-income").Instance.Value);
    var stored = await ReadGoalAsync();
    Assert.Null(stored.DesiredMonthlyIncome);
    Assert.Null(stored.IncomeCurrency);
  }

  private IRenderedComponent<SettingsPage> RenderSettings()
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-weekly-target");
    return cut;
  }

  private async Task<IRenderedComponent<SettingsPage>> RenderWithStoredIncomeAsync()
  {
    await using (var db = Database.CreateContext(SeedData.OwnerId))
    {
      var goal = await db.SearchGoals.SingleAsync();
      goal.SetDesiredIncome(5000, "EUR");
      await db.SaveChangesAsync();
    }

    return RenderSettings();
  }
}
