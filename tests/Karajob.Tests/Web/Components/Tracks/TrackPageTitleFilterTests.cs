using Bunit;
using Karajob.Application.Tracks;
using Karajob.Web.Components.Tracks;
using Microsoft.AspNetCore.Components.Web;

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

  private async Task<IRenderedComponent<TrackPage>> RenderTrackAsync()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU"));
    return Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
  }

  [Fact]
  public async Task Render_TrackWithoutTerms_HasBothInputsAndNoChips()
  {
    var cut = await RenderTrackAsync();

    cut.WaitForElement(KeywordInput);
    cut.WaitForElement(StopWordInput);
    Assert.Empty(cut.FindAll(KeywordChip));
    Assert.Empty(cut.FindAll(StopWordChip));
  }

  [Fact]
  public async Task Keywords_TypeAndEnter_AddsTrimmedChip()
  {
    var cut = await RenderTrackAsync();

    TypeAndEnter(cut, KeywordInput, "  Unity + Lead  ");

    cut.WaitForAssertion(() => Assert.Equal(["Unity + Lead"], ChipTexts(cut, KeywordChip)));
    Assert.Empty(cut.FindAll(StopWordChip));
  }

  [Fact]
  public async Task Keywords_TypeAndEnter_ClearsInput()
  {
    var cut = await RenderTrackAsync();

    TypeAndEnter(cut, KeywordInput, "Unity");

    cut.WaitForAssertion(() => Assert.Equal("", cut.Find(KeywordInput).GetAttribute("value") ?? ""));
  }

  [Fact]
  public async Task Keywords_BlankAndEnter_AddsNoChip()
  {
    var cut = await RenderTrackAsync();

    TypeAndEnter(cut, KeywordInput, "   ");

    Assert.Empty(cut.FindAll(KeywordChip));
  }

  [Fact]
  public async Task Keywords_TwoEntries_AddsTwoChips()
  {
    var cut = await RenderTrackAsync();

    TypeAndEnter(cut, KeywordInput, "Unity");
    cut.WaitForAssertion(() => Assert.Single(cut.FindAll(KeywordChip)));
    TypeAndEnter(cut, KeywordInput, "Godot");

    cut.WaitForAssertion(() => Assert.Equal(["Unity", "Godot"], ChipTexts(cut, KeywordChip)));
  }

  [Fact]
  public async Task Keywords_TypeAndBlur_AddsChipAndClearsInput()
  {
    var cut = await RenderTrackAsync();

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

    cut.WaitForAssertion(() => Assert.Contains("+", cut.Find(".track-title-keywords .mud-input-error").TextContent));
    Assert.Empty((await Service.FindAsync(created.Id))!.TitleKeywords);
  }

  [Fact]
  public async Task StopWords_TypeAndEnter_AddsTrimmedChip()
  {
    var cut = await RenderTrackAsync();

    TypeAndEnter(cut, StopWordInput, " Manager ");

    cut.WaitForAssertion(() => Assert.Equal(["Manager"], ChipTexts(cut, StopWordChip)));
    Assert.Empty(cut.FindAll(KeywordChip));
  }

  [Fact]
  public async Task StopWords_BlankAndEnter_AddsNoChip()
  {
    var cut = await RenderTrackAsync();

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
  public async Task Save_ChipsAdded_PersistsBothLists()
  {
    var created = await Service.CreateAsync(Input("Gamedev EU"));
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));

    TypeAndEnter(cut, KeywordInput, "Unreal + Lead");
    TypeAndEnter(cut, StopWordInput, "Manager");

    var saved = await WaitForTrackAsync(created.Id, t => t.TitleKeywords.Count == 1 && t.TitleStopWords.Count == 1);
    Assert.Equal(["Unreal + Lead"], saved.TitleKeywords);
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

    var saved = await WaitForTrackAsync(created.Id, t => t.TitleKeywords.Count == 1);
    Assert.Equal(["Godot"], saved.TitleKeywords);
  }

  [Fact]
  public async Task Render_KeywordsHint_SaysTrackWithoutKeywordsIsSkipped()
  {
    var cut = await RenderTrackAsync();

    cut.WaitForElement(KeywordInput);

    var keywords = cut.Find(".track-title-keywords").TextContent;
    Assert.Contains("without keywords the scanner skips the track", keywords);
    Assert.DoesNotContain("matches every title", keywords);
  }
}
