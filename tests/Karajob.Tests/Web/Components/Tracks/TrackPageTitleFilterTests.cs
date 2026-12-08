using Bunit;
using Karajob.Application.Tracks;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Components.Tracks;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Tracks;

public class TrackPageTitleFilterTests : TrackWebFixture
{
  private const string KeywordInput = ".track-title-keywords input";
  private const string StopWordInput = ".track-title-stopwords input";
  private const string KeywordChip = ".track-title-keyword";
  private const string StopWordChip = ".track-title-stopword";

  private static void TypeAndEnter(IRenderedComponent<TrackPage> cut, string inputSelector, string text)
  {
    cut.WaitForElement(inputSelector).Input(text);
    cut.Find(inputSelector).KeyDown(new KeyboardEventArgs { Key = "Enter" });
  }

  private static List<string> ChipTexts(IRenderedComponent<TrackPage> cut, string chipSelector)
  {
    return cut.FindAll(chipSelector).Select(c => c.TextContent.Trim()).ToList();
  }

  private static void ClickSave(IRenderedComponent<TrackPage> cut)
  {
    cut.WaitForAssertion(() => cut.Find(".track-save").Click());
  }

  [Fact]
  public void Render_NewTrack_HasBothInputsAndNoChips()
  {
    var cut = Context.Render<TrackPage>();

    cut.WaitForElement(KeywordInput);
    cut.WaitForElement(StopWordInput);
    Assert.Empty(cut.FindAll(KeywordChip));
    Assert.Empty(cut.FindAll(StopWordChip));
  }

  [Fact]
  public void Keywords_TypeAndEnter_AddsTrimmedChip()
  {
    var cut = Context.Render<TrackPage>();

    TypeAndEnter(cut, KeywordInput, "  Unity + Lead  ");

    cut.WaitForAssertion(() => Assert.Equal(["Unity + Lead"], ChipTexts(cut, KeywordChip)));
    Assert.Empty(cut.FindAll(StopWordChip));
  }

  [Fact]
  public void Keywords_TypeAndEnter_ClearsInput()
  {
    var cut = Context.Render<TrackPage>();

    TypeAndEnter(cut, KeywordInput, "Unity");

    cut.WaitForAssertion(() => Assert.Equal("", cut.Find(KeywordInput).GetAttribute("value") ?? ""));
  }

  [Fact]
  public void Keywords_BlankAndEnter_AddsNoChip()
  {
    var cut = Context.Render<TrackPage>();

    TypeAndEnter(cut, KeywordInput, "   ");

    Assert.Empty(cut.FindAll(KeywordChip));
  }

  [Fact]
  public void Keywords_TwoEntries_AddsTwoChips()
  {
    var cut = Context.Render<TrackPage>();

    TypeAndEnter(cut, KeywordInput, "Unity");
    cut.WaitForAssertion(() => Assert.Single(cut.FindAll(KeywordChip)));
    TypeAndEnter(cut, KeywordInput, "Godot");

    cut.WaitForAssertion(() => Assert.Equal(["Unity", "Godot"], ChipTexts(cut, KeywordChip)));
  }

  [Fact]
  public void Keywords_TypeAndBlur_AddsChipAndClearsInput()
  {
    var cut = Context.Render<TrackPage>();

    cut.WaitForElement(KeywordInput).Input("Godot");
    cut.Find(KeywordInput).Blur();

    cut.WaitForAssertion(() =>
    {
      Assert.Equal(["Godot"], ChipTexts(cut, KeywordChip));
      Assert.Equal("", cut.Find(KeywordInput).GetAttribute("value") ?? "");
    });
  }

  [Fact]
  public async Task Save_InvalidKeyword_ShowsErrorUnderKeywords()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU"));
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    TypeAndEnter(cut, KeywordInput, "Unity +");
    cut.WaitForAssertion(() => Assert.Single(cut.FindAll(KeywordChip)));

    ClickSave(cut);

    cut.WaitForAssertion(() => Assert.Contains("+", cut.Find(".track-title-keywords .mud-input-error").TextContent));
    Assert.Empty((await Service.FindAsync(created.Id))!.TitleKeywords);
  }

  [Fact]
  public void StopWords_TypeAndEnter_AddsTrimmedChip()
  {
    var cut = Context.Render<TrackPage>();

    TypeAndEnter(cut, StopWordInput, " Manager ");

    cut.WaitForAssertion(() => Assert.Equal(["Manager"], ChipTexts(cut, StopWordChip)));
    Assert.Empty(cut.FindAll(KeywordChip));
  }

  [Fact]
  public void StopWords_BlankAndEnter_AddsNoChip()
  {
    var cut = Context.Render<TrackPage>();

    TypeAndEnter(cut, StopWordInput, "   ");

    Assert.Empty(cut.FindAll(StopWordChip));
  }

  [Fact]
  public async Task Render_ExistingTrack_ShowsStoredChips()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with
    {
      TitleKeywords = ["Unity + Lead", "QA"],
      TitleStopWords = ["Manager"],
    });

    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForAssertion(() =>
    {
      Assert.Equal(["Unity + Lead", "QA"], ChipTexts(cut, KeywordChip));
      Assert.Equal(["Manager"], ChipTexts(cut, StopWordChip));
    });
  }

  [Fact]
  public async Task Keywords_ChipCloseClicked_RemovesOnlyThatChip()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { TitleKeywords = ["Unity", "Godot"] });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(KeywordChip).Count));

    var chip = cut.FindAll(KeywordChip).Single(c => c.TextContent.Trim() == "Unity");
    chip.QuerySelector(".mud-chip-close-button")!.Click();

    cut.WaitForAssertion(() => Assert.Equal(["Godot"], ChipTexts(cut, KeywordChip)));
  }

  [Fact]
  public async Task StopWords_ChipCloseClicked_RemovesChip()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { TitleStopWords = ["Manager", "Intern"] });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(StopWordChip).Count));

    var chip = cut.FindAll(StopWordChip).Single(c => c.TextContent.Trim() == "Manager");
    chip.QuerySelector(".mud-chip-close-button")!.Click();

    cut.WaitForAssertion(() => Assert.Equal(["Intern"], ChipTexts(cut, StopWordChip)));
  }

  [Fact]
  public async Task Save_NewTrackWithChips_PersistsBothLists()
  {
    var cut = Context.Render<TrackPage>();
    cut.WaitForElement(".track-role");
    var roleSelect = cut.FindComponents<MudAutocomplete<Guid?>>().Single(c => c.Instance.Class!.Contains("track-role"));
    await cut.InvokeAsync(() => roleSelect.Instance.ValueChanged.InvokeAsync(SeedData.UnrealDeveloperRoleId));
    cut.WaitForAssertion(() => Assert.Equal("Unreal Developer RU", cut.Find(".track-name input").GetAttribute("value")));
    TypeAndEnter(cut, KeywordInput, "Unreal + Lead");
    TypeAndEnter(cut, StopWordInput, "Manager");
    cut.WaitForAssertion(() =>
    {
      Assert.Single(cut.FindAll(KeywordChip));
      Assert.Single(cut.FindAll(StopWordChip));
    });

    ClickSave(cut);

    var deadline = DateTime.UtcNow.AddSeconds(5);
    IReadOnlyList<TrackListItem> items = [];
    while (DateTime.UtcNow < deadline && items.Count == 0)
    {
      items = await Service.ListAsync();
      await Task.Delay(50);
    }

    var saved = await Service.FindAsync(Assert.Single(items).Id);
    Assert.Equal(["Unreal + Lead"], saved!.TitleKeywords);
    Assert.Equal(["Manager"], saved.TitleStopWords);
  }

  [Fact]
  public async Task Save_ExistingTrackAfterRemovingChip_PersistsRemainingChips()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { TitleKeywords = ["Unity", "Godot"] });
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(KeywordChip).Count));
    cut.FindAll(KeywordChip).Single(c => c.TextContent.Trim() == "Unity")
      .QuerySelector(".mud-chip-close-button")!.Click();
    cut.WaitForAssertion(() => Assert.Single(cut.FindAll(KeywordChip)));

    ClickSave(cut);

    var deadline = DateTime.UtcNow.AddSeconds(5);
    IReadOnlyList<string> keywords = ["Unity", "Godot"];
    while (DateTime.UtcNow < deadline && keywords.Count != 1)
    {
      keywords = (await Service.FindAsync(created.Id))!.TitleKeywords;
      await Task.Delay(50);
    }

    Assert.Equal(["Godot"], keywords);
  }
}
