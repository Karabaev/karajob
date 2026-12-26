using Bunit;
using Karajob.Application.Goals;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Web.Components.Settings;
using Microsoft.EntityFrameworkCore;
using MudBlazor;
using SettingsPage = Karajob.Web.Components.Pages.Settings;

namespace Karajob.Tests.Web.Components.Pages;

public class SettingsPageWellBeingTests : SettingsWebFixture
{
  [Fact]
  public void Render_DefaultGoal_ShowsDefaultWellBeingThreshold()
  {
    var cut = Context.Render<SettingsPage>();

    cut.WaitForAssertion(() => Assert.Equal(2, Numeric(cut).Instance.Value));
  }

  [Fact]
  public async Task Render_StoredThreshold_ShowsStoredValue()
  {
    await StoreThresholdAsync(4);

    var cut = Context.Render<SettingsPage>();

    cut.WaitForAssertion(() => Assert.Equal(4, Numeric(cut).Instance.Value));
  }

  [Fact]
  public async Task Edit_Threshold_PersistsThroughSearchGoalService()
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-wellbeing-threshold");
    await cut.InvokeAsync(() => Numeric(cut).Instance.ValueChanged.InvokeAsync(5));

    var saved = await WaitForGoalAsync(g => g.WellBeingThreshold == 5);
    Assert.Equal(5, saved.WellBeingThreshold);
  }

  [Fact]
  public async Task Edit_Threshold_KeepsOtherSettings()
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-wellbeing-threshold");
    await cut.InvokeAsync(() => Numeric(cut).Instance.ValueChanged.InvokeAsync(3));

    var saved = await WaitForGoalAsync(g => g.WellBeingThreshold == 3);
    Assert.Equal(10, saved.WeeklyApplicationTarget);
    Assert.Equal(30, saved.ConversionThresholdPermille);
    Assert.Equal(30, saved.MinSampleSize);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(6)]
  public async Task Edit_ThresholdOutOfRange_DoesNotSaveAndMarksFieldInvalid(int value)
  {
    var cut = Context.Render<SettingsPage>();
    cut.WaitForElement(".settings-wellbeing-threshold");
    await cut.InvokeAsync(() => Numeric(cut).Instance.ValueChanged.InvokeAsync(value));

    cut.WaitForAssertion(() => Assert.True(Numeric(cut).Instance.Error));
    Assert.Equal(2, (await ReadGoalAsync()).WellBeingThreshold);
  }

  private async Task StoreThresholdAsync(int threshold)
  {
    await using var context = Database.CreateContext(SeedData.OwnerId);
    var goal = await context.SearchGoals.SingleAsync();
    goal.WellBeingThreshold = threshold;
    await context.SaveChangesAsync();
  }

  private static IRenderedComponent<MudNumericField<int?>> Numeric(IRenderedComponent<SettingsPage> cut)
  {
    return cut.FindComponents<MudNumericField<int?>>().Single(c => c.Instance.Class?.Contains("settings-wellbeing-threshold") == true);
  }
}
