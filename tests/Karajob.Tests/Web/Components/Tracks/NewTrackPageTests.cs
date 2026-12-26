using Bunit;
using Karajob.Domain.Tracks;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Components.Tracks;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Tracks;

public class NewTrackPageTests : TrackWebFixture
{
  [Fact]
  public void Render_DefaultsToRussianAndRemote()
  {
    var cut = Render();

    Assert.Equal<Guid?>(SeedData.RussianLanguageId, Select(cut, "track-language").Instance.Value);
    Assert.True(FormatBox(cut, "track-format-remote").Instance.Value);
    Assert.False(FormatBox(cut, "track-format-hybrid").Instance.Value);
  }

  [Fact]
  public async Task SelectRoleAndLanguage_SuggestsName()
  {
    var cut = Render();

    await SelectAsync(cut, "track-role", SeedData.UnityDeveloperRoleId);
    cut.WaitForAssertion(() => Assert.Equal("Unity Developer RU", NameValue(cut)));
    await SelectAsync(cut, "track-language", SeedData.EnglishLanguageId);

    cut.WaitForAssertion(() => Assert.Equal("Unity Developer EN", NameValue(cut)));
  }

  [Fact]
  public async Task SelectRole_AfterNameEditedByHand_KeepsName()
  {
    var cut = Render();
    cut.Find(".track-name input").Input("My Own Name");

    await SelectAsync(cut, "track-role", SeedData.UnityDeveloperRoleId);

    cut.WaitForAssertion(() => Assert.Equal<Guid?>(SeedData.UnityDeveloperRoleId, Select(cut, "track-role").Instance.Value));
    Assert.Equal("My Own Name", NameValue(cut));
  }

  [Fact]
  public async Task Create_WithoutRole_ShowsRoleErrorAndPersistsNothing()
  {
    var cut = Render();
    cut.Find(".track-name input").Input("Some name");

    cut.Find(".track-save").Click();

    cut.WaitForAssertion(() => Assert.Contains("Role is required", cut.Markup));
    Assert.Empty(await Service.ListAsync());
  }

  [Fact]
  public async Task Create_Valid_PersistsDraftTrackAndNavigatesToIt()
  {
    var cut = Render();
    var navigation = Context.Services.GetRequiredService<NavigationManager>();
    await SelectAsync(cut, "track-role", SeedData.UnrealDeveloperRoleId);
    await SelectAsync(cut, "track-language", SeedData.EnglishLanguageId);
    await cut.InvokeAsync(() => FormatBox(cut, "track-format-hybrid").Instance.ValueChanged.InvokeAsync(true));

    cut.Find(".track-save").Click();

    var deadline = DateTime.UtcNow.AddSeconds(3);
    var items = await Service.ListAsync();
    while (DateTime.UtcNow < deadline && items.Count == 0)
    {
      await Task.Delay(50);
      items = await Service.ListAsync();
    }

    var saved = await Service.FindAsync(Assert.Single(items).Id);
    Assert.Equal("Unreal Developer EN", saved!.Name);
    Assert.Equal(SeedData.UnrealDeveloperRoleId, saved.RoleId);
    Assert.Equal(SeedData.EnglishLanguageId, saved.LanguageId);
    Assert.Equal(WorkFormat.Remote | WorkFormat.Hybrid, saved.WorkFormat);
    Assert.Equal(TrackStatus.Draft, saved.Status);
    cut.WaitForAssertion(() => Assert.EndsWith($"/tracks/{saved.Id}", navigation.Uri));
  }

  [Fact]
  public void Render_HasNoStatusPlatformKeywordOrPositioningFields()
  {
    var cut = Render();

    Assert.Empty(cut.FindAll(
      ".track-status, .track-platforms, .track-title-keywords, .track-title-stopwords, .track-positioning, .track-criteria"));
  }

  private IRenderedComponent<NewTrackPage> Render()
  {
    var cut = Context.Render<NewTrackPage>();
    cut.WaitForElement(".track-save");
    return cut;
  }

  private static string? NameValue(IRenderedComponent<NewTrackPage> cut)
  {
    return cut.Find(".track-name input").GetAttribute("value");
  }

  private static IRenderedComponent<MudAutocomplete<Guid?>> Select(IRenderedComponent<NewTrackPage> cut, string cssClass)
  {
    return cut.FindComponents<MudAutocomplete<Guid?>>().Single(c => c.Instance.Class!.Contains(cssClass));
  }

  private static Task SelectAsync(IRenderedComponent<NewTrackPage> cut, string cssClass, Guid value)
  {
    var select = Select(cut, cssClass);
    return cut.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync(value));
  }

  private static IRenderedComponent<MudCheckBox<bool>> FormatBox(IRenderedComponent<NewTrackPage> cut, string cssClass)
  {
    return cut.FindComponents<MudCheckBox<bool>>().Single(c => c.Instance.Class?.Contains(cssClass) == true);
  }
}
