using Bunit;
using Karajob.Application.Tracks;
using Karajob.Domain.Cvs;
using Karajob.Domain.Tracks;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Components.Catalogs;
using Karajob.Web.Components.Tracks;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Tracks;

public class TrackPageAutosaveTests : TrackWebFixture
{
  private const string KeywordInput = ".track-title-keywords input";

  private Guid _trackId;

  [Fact]
  public async Task Render_HasHeaderControlsAndNoSaveButton()
  {
    var cut = await RenderTrackAsync();

    Assert.NotNull(cut.Find(".track-header .track-status"));
    Assert.NotNull(cut.Find(".track-header .track-delete"));
    Assert.Empty(cut.FindAll(".track-save"));
    Assert.Empty(cut.FindAll(".track-saved"));
  }

  [Fact]
  public async Task CommitName_PersistsNameAndShowsSavedCaption()
  {
    var cut = await RenderTrackAsync();

    CommitName(cut, "Gamedev Europe");

    await WaitForTrackAsync(_trackId, t => t.Name == "Gamedev Europe");
    cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".track-header .track-saved")));
  }

  [Fact]
  public async Task CommitName_Blank_ShowsErrorAndStoresNothing()
  {
    var cut = await RenderTrackAsync();

    CommitName(cut, "  ");

    cut.WaitForElement(".track-name .mud-input-error");
    Assert.Equal("Gamedev EU", (await Service.FindAsync(_trackId))!.Name);
  }

  [Theory]
  [InlineData("language")]
  [InlineData("format")]
  [InlineData("locations")]
  [InlineData("platforms")]
  [InlineData("engines")]
  [InlineData("industries")]
  [InlineData("positioning")]
  [InlineData("cv")]
  public async Task Edit_Field_PersistsWithoutSave(string field)
  {
    var cvId = await CreateCvAsync();
    var cut = await RenderTrackAsync();

    switch (field)
    {
      case "language":
        var language = cut.FindComponents<MudAutocomplete<Guid?>>().Single(c => c.Instance.Class!.Contains("track-language"));
        await cut.InvokeAsync(() => language.Instance.ValueChanged.InvokeAsync(SeedData.EnglishLanguageId));
        break;
      case "format":
        await cut.InvokeAsync(() => FormatBox(cut, "track-format-hybrid").Instance.ValueChanged.InvokeAsync(true));
        break;
      case "locations":
        await ChangeValuesAsync(cut, "track-locations", SeedData.EuLocationId);
        break;
      case "platforms":
        await ChangeValuesAsync(cut, "track-platforms", SeedData.PcPlatformId);
        break;
      case "engines":
        await ChangeValuesAsync(cut, "track-engines", SeedData.GodotEngineId);
        break;
      case "industries":
        cut.Find(".track-industries textarea").Change("fintech");
        break;
      case "positioning":
        cut.Find(".track-positioning textarea").Input("Senior developer");
        cut.WaitForElement(".track-positioning .commit-field-save").Click();
        break;
      default:
        var cv = cut.FindComponents<MudSelect<Guid?>>().Single(c => c.Instance.Class?.Contains("track-cv") == true);
        await cut.InvokeAsync(() => cv.Instance.ValueChanged.InvokeAsync(cvId));
        break;
    }

    await WaitForTrackAsync(_trackId, t => field switch
    {
      "language" => t.LanguageId == SeedData.EnglishLanguageId,
      "format" => t.WorkFormat == (WorkFormat.Remote | WorkFormat.Hybrid),
      "locations" => t.LocationIds.SequenceEqual([SeedData.EuLocationId]),
      "platforms" => t.PlatformIds.SequenceEqual([SeedData.PcPlatformId]),
      "engines" => t.EngineIds.SequenceEqual([SeedData.GodotEngineId]),
      "industries" => t.Industries.SequenceEqual(["fintech"]),
      "positioning" => t.Positioning == "Senior developer",
      _ => t.PrimaryCvDocumentId == cvId,
    });
  }

  [Fact]
  public async Task InvalidKeyword_ShowsChipAndErrorWhileOtherFieldsStillSave()
  {
    var cut = await RenderTrackAsync();
    AddKeyword(cut, "Unity +");
    cut.WaitForElement(".track-title-keywords .mud-input-error");

    CommitName(cut, "Gamedev Europe");

    var saved = await WaitForTrackAsync(_trackId, t => t.Name == "Gamedev Europe");
    Assert.Empty(saved.TitleKeywords);
    Assert.Equal("Unity +", cut.Find(".track-title-keyword").TextContent.Trim());
    Assert.NotEmpty(cut.FindAll(".track-title-keywords .mud-input-error"));
  }

  [Fact]
  public async Task InvalidKeyword_ChipRemoved_ClearsError()
  {
    var cut = await RenderTrackAsync();
    AddKeyword(cut, "Unity +");
    cut.WaitForElement(".track-title-keywords .mud-input-error");

    cut.Find(".track-title-keyword .mud-chip-close-button").Click();

    cut.WaitForAssertion(() =>
    {
      Assert.Empty(cut.FindAll(".track-title-keyword"));
      Assert.Empty(cut.FindAll(".track-title-keywords .mud-input-error"));
    });
  }

  [Fact]
  public async Task UncheckLastWorkFormat_ShowsErrorAndKeepsStoredFormat()
  {
    var cut = await RenderTrackAsync();

    await cut.InvokeAsync(() => FormatBox(cut, "track-format-remote").Instance.ValueChanged.InvokeAsync(false));

    cut.WaitForAssertion(() => Assert.Contains("Choose at least one work format", cut.Markup));
    Assert.Equal(WorkFormat.Remote, (await Service.FindAsync(_trackId))!.WorkFormat);
  }

  [Fact]
  public async Task ActivateNeverStartedTrack_Confirmed_PersistsActiveAndStartDate()
  {
    var dialogs = RenderDialogs();
    var cut = await RenderTrackAsync();

    var change = ChangeStatus(cut, TrackStatus.Active);
    dialogs.WaitForElement(".mud-message-box__yes-button").Click();

    var saved = await WaitForTrackAsync(_trackId, t => t.Status == TrackStatus.Active);
    Assert.NotNull(saved.StartedAt);
    await change.WaitAsync(TimeSpan.FromSeconds(3));
  }

  [Fact]
  public async Task ActivateNeverStartedTrack_Cancelled_StoresNothingAndShowsDraft()
  {
    var dialogs = RenderDialogs();
    var cut = await RenderTrackAsync();

    var select = StatusSelect(cut).Instance;
    var change = cut.InvokeAsync(() => select.SelectOption(TrackStatus.Active));
    dialogs.WaitForElement(".mud-message-box__cancel-button").Click();

    await change.WaitAsync(TimeSpan.FromSeconds(3));
    cut.WaitForAssertion(() => Assert.NotSame(select, StatusSelect(cut).Instance));
    Assert.Equal(TrackStatus.Draft, StatusSelect(cut).Instance.Value);
    var stored = (await Service.FindAsync(_trackId))!;
    Assert.Equal(TrackStatus.Draft, stored.Status);
    Assert.Null(stored.StartedAt);
  }

  [Theory]
  [InlineData(TrackStatus.Active, TrackStatus.Paused)]
  [InlineData(TrackStatus.Paused, TrackStatus.Active)]
  [InlineData(TrackStatus.Draft, TrackStatus.Paused)]
  public async Task ChangeStatus_NotAFirstActivation_SavesWithoutDialog(TrackStatus from, TrackStatus to)
  {
    var dialogs = RenderDialogs();
    var created = await Service.CreateAsync(Input("Gamedev EU") with { Status = from == TrackStatus.Paused ? TrackStatus.Active : from });
    if (from == TrackStatus.Paused)
    {
      await Service.UpdateAsync(created.Id, Input("Gamedev EU") with { Status = TrackStatus.Paused });
    }

    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".track-status");

    _ = ChangeStatus(cut, to);

    await WaitForTrackAsync(created.Id, t => t.Status == to);
    Assert.Empty(dialogs.FindAll(".mud-message-box__yes-button"));
  }

  [Fact]
  public async Task CriteriaCardVersion_NameKeywordAndPlatformEdits_KeepIt()
  {
    var cut = await RenderTrackAsync(TrackStatus.Active);
    var version = CardVersion(cut);

    CommitName(cut, "Gamedev Europe");
    AddKeyword(cut, "Unity");
    await ChangeValuesAsync(cut, "track-platforms", SeedData.PcPlatformId);

    await WaitForTrackAsync(_trackId, t => t.Name == "Gamedev Europe" && t.TitleKeywords.Count == 1 && t.PlatformIds.Count == 1);
    cut.WaitForElement(".track-saved");
    Assert.Equal(version, CardVersion(cut));
  }

  [Fact]
  public async Task CriteriaCardVersion_StatusChange_ChangesIt()
  {
    var cut = await RenderTrackAsync(TrackStatus.Active);
    var version = CardVersion(cut);

    _ = ChangeStatus(cut, TrackStatus.Paused);

    cut.WaitForAssertion(() => Assert.NotEqual(version, CardVersion(cut)));
  }

  [Fact]
  public async Task CommitName_TrackDisabledElsewhere_KeepsTheDecisionAndShowsIt()
  {
    var cut = await RenderTrackAsync(TrackStatus.Active);
    await Decisions.RecordDecisionAsync(_trackId, new DecisionInput(TrackDecisionKind.Disable, "Not a fit", null, null));

    CommitName(cut, "Gamedev Europe");

    var saved = await WaitForTrackAsync(_trackId, t => t.Name == "Gamedev Europe");
    Assert.Equal(TrackStatus.Disabled, saved.Status);
    cut.WaitForAssertion(() =>
    {
      Assert.Equal(TrackStatus.Disabled, StatusSelect(cut).Instance.Value);
      Assert.Single(cut.FindAll(".track-decision-item"));
    });
  }

  [Fact]
  public async Task Decision_Recorded_RefreshesHistoryAndCriteria()
  {
    var dialogs = RenderDialogs();
    var cut = await RenderTrackAsync(TrackStatus.Active);
    var version = CardVersion(cut);

    cut.Find(".track-decision-button").Click();
    dialogs.WaitForAssertion(() => Assert.False(dialogs.Find(".decision-save").HasAttribute("disabled")));
    dialogs.Find(".decision-save").Click();

    cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".track-decision-item")));
    Assert.NotEqual(version, CardVersion(cut));
  }

  [Fact]
  public async Task Delete_Confirmed_DeletesAndOpensTheList()
  {
    var dialogs = RenderDialogs();
    var cut = await RenderTrackAsync();

    cut.Find(".track-delete").Click();
    dialogs.WaitForElement(".mud-message-box__yes-button").Click();

    cut.WaitForAssertion(() => Assert.EndsWith("/tracks", Context.Services.GetRequiredService<NavigationManager>().Uri));
    Assert.Null(await Service.FindAsync(_trackId));
  }

  private async Task<IRenderedComponent<TrackPage>> RenderTrackAsync(TrackStatus status = TrackStatus.Draft)
  {
    var created = await Service.CreateAsync(Input("Gamedev EU") with { Status = status });
    _trackId = created.Id;
    var cut = Context.Render<TrackPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".track-name .inline-text-display");
    return cut;
  }

  private IRenderedComponent<MudDialogProvider> RenderDialogs()
  {
    Context.Render<MudPopoverProvider>();
    return Context.Render<MudDialogProvider>();
  }

  private async Task<Guid> CreateCvAsync()
  {
    await using var context = Database.CreateContext(SeedData.OwnerId);
    var cv = new CvDocument(SeedData.OwnerId, "Main CV", SeedData.RussianLanguageId, DateTime.UtcNow);
    context.CvDocuments.Add(cv);
    await context.SaveChangesAsync();
    return cv.Id;
  }

  private static void CommitName(IRenderedComponent<TrackPage> cut, string name)
  {
    cut.Find(".track-name .inline-text-display").Click();
    cut.Find(".track-name .inline-text-input input").Input(name);
    cut.Find(".track-name .inline-text-input input").KeyDown(Key.Enter);
  }

  private static void AddKeyword(IRenderedComponent<TrackPage> cut, string term)
  {
    cut.Find(KeywordInput).Input(term);
    cut.Find(KeywordInput).KeyDown(new KeyboardEventArgs { Key = "Enter" });
  }

  private static Task ChangeValuesAsync(IRenderedComponent<TrackPage> cut, string cssClass, Guid value)
  {
    var field = cut.FindComponents<CatalogMultiAutocomplete>().Single(c => c.Instance.Class!.Contains(cssClass));
    return cut.InvokeAsync(() => field.Instance.ValuesChanged.InvokeAsync([value]));
  }

  private static IRenderedComponent<MudSelect<TrackStatus>> StatusSelect(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindComponents<MudSelect<TrackStatus>>().Single(c => c.Instance.Class?.Contains("track-status") == true);
  }

  // Not awaited by callers that answer a dialog: the callback completes only after the answer.
  private static Task ChangeStatus(IRenderedComponent<TrackPage> cut, TrackStatus status)
  {
    var select = StatusSelect(cut);
    return cut.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync(status));
  }

  private static int CardVersion(IRenderedComponent<TrackPage> cut)
  {
    return cut.FindComponent<TrackCriteriaCard>().Instance.Version;
  }

  private static IRenderedComponent<MudCheckBox<bool>> FormatBox(IRenderedComponent<TrackPage> cut, string cssClass)
  {
    return cut.FindComponents<MudCheckBox<bool>>().Single(c => c.Instance.Class?.Contains(cssClass) == true);
  }
}
