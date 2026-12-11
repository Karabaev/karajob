using Bunit;
using Karajob.Application.JobBoards;
using Karajob.Tests.Web.Components.Shared;
using Karajob.Web.Components.JobBoards;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.JobBoards;

public class JobBoardDialogTests : JobBoardWebFixture
{
  private static readonly TimeSpan FetchTimeout = TimeSpan.FromSeconds(5);

  [Fact]
  public async Task Render_Add_UrlFieldComesBeforeNameField()
  {
    var (provider, _) = await ShowDialogAsync(new DialogParameters<JobBoardDialog>());

    var markup = provider.Markup;
    var urlIndex = markup.IndexOf("job-board-form-url", StringComparison.Ordinal);
    var nameIndex = markup.IndexOf("job-board-form-name", StringComparison.Ordinal);
    Assert.True(urlIndex >= 0);
    Assert.True(nameIndex >= 0);
    Assert.True(urlIndex < nameIndex);
  }

  [Fact]
  public async Task Input_Add_ValidUrl_FillsNameFromFetchedTitle()
  {
    TitleReader.Title = "LinkedIn Jobs";
    var (provider, _) = await ShowDialogAsync(new DialogParameters<JobBoardDialog>());

    await InputAsync(provider, ".job-board-form-url input", "https://www.linkedin.com/jobs");

    provider.WaitForAssertion(
      () => Assert.Equal("LinkedIn Jobs", provider.Find(".job-board-form-name input").GetAttribute("value")),
      FetchTimeout);
    Assert.Equal("https://www.linkedin.com/jobs", Assert.Single(TitleReader.RequestedUrls));
  }

  [Fact]
  public async Task Input_Add_NameTypedByUser_IsNotOverwrittenByLaterUrlChange()
  {
    TitleReader.Title = "LinkedIn Jobs";
    var (provider, _) = await ShowDialogAsync(new DialogParameters<JobBoardDialog>());
    await InputAsync(provider, ".job-board-form-name input", "My board");

    await InputAsync(provider, ".job-board-form-url input", "https://www.linkedin.com/jobs");

    await Task.Delay(TimeSpan.FromSeconds(1.5));
    Assert.Equal("My board", provider.Find(".job-board-form-name input").GetAttribute("value"));
  }

  [Fact]
  public async Task Input_Add_UrlChangedAfterAutoFill_RefreshesAutoFilledName()
  {
    TitleReader.Title = "First";
    var (provider, _) = await ShowDialogAsync(new DialogParameters<JobBoardDialog>());
    await InputAsync(provider, ".job-board-form-url input", "https://first.example.com");
    provider.WaitForAssertion(
      () => Assert.Equal("First", provider.Find(".job-board-form-name input").GetAttribute("value")),
      FetchTimeout);

    TitleReader.Title = "Second";
    await InputAsync(provider, ".job-board-form-url input", "https://second.example.com");

    provider.WaitForAssertion(
      () => Assert.Equal("Second", provider.Find(".job-board-form-name input").GetAttribute("value")),
      FetchTimeout);
  }

  [Fact]
  public async Task Input_Add_TitleNotAvailable_LeavesNameEmpty()
  {
    TitleReader.Title = null;
    var (provider, _) = await ShowDialogAsync(new DialogParameters<JobBoardDialog>());

    await InputAsync(provider, ".job-board-form-url input", "https://www.linkedin.com/jobs");

    provider.WaitForAssertion(() => Assert.NotEmpty(TitleReader.RequestedUrls), FetchTimeout);
    Assert.Equal(string.Empty, provider.Find(".job-board-form-name input").GetAttribute("value") ?? string.Empty);
  }

  [Fact]
  public async Task Input_Edit_UrlChanged_KeepsExistingName()
  {
    var existing = await Service.CreateAsync(Input("My LinkedIn", "https://www.linkedin.com/jobs"));
    TitleReader.Title = "Some Other Title";
    var parameters = new DialogParameters<JobBoardDialog> { { x => x.Item, existing } };
    var (provider, _) = await ShowDialogAsync(parameters);

    await InputAsync(provider, ".job-board-form-url input", "https://hh.ru/");

    await Task.Delay(TimeSpan.FromSeconds(1.5));
    Assert.Equal("My LinkedIn", provider.Find(".job-board-form-name input").GetAttribute("value"));
  }

  [Fact]
  public async Task Save_Add_BlankNameAndNoFetchedTitle_ShowsNameErrorAndCreatesNothing()
  {
    TitleReader.Title = null;
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<JobBoardDialog>());
    await InputAsync(provider, ".job-board-form-url input", "https://www.linkedin.com/jobs");
    provider.WaitForAssertion(() => Assert.NotEmpty(TitleReader.RequestedUrls), FetchTimeout);

    await provider.InvokeAsync(() => provider.Find(".mud-dialog-actions .mud-button-filled").Click());

    provider.WaitForAssertion(() => Assert.NotEmpty(provider.FindAll(".job-board-form-name .mud-input-error")), FetchTimeout);
    Assert.False(reference.Result!.IsCompleted);
    Assert.Empty(await Service.ListAsync(null));
  }

  [Fact]
  public async Task Save_Add_AutoFilledName_CreatesBoardWithFetchedName()
  {
    TitleReader.Title = "LinkedIn Jobs";
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<JobBoardDialog>());
    await InputAsync(provider, ".job-board-form-url input", "https://www.linkedin.com/jobs");
    provider.WaitForAssertion(
      () => Assert.Equal("LinkedIn Jobs", provider.Find(".job-board-form-name input").GetAttribute("value")),
      FetchTimeout);

    await provider.InvokeAsync(() => provider.Find(".mud-dialog-actions .mud-button-filled").Click());

    await reference.Result!.WaitAsync(FetchTimeout);
    var board = Assert.Single(await Service.ListAsync(null));
    Assert.Equal("LinkedIn Jobs", board.Name);
  }

  [Fact]
  public async Task Save_Add_WithFeedUrl_CreatesBoardWithFeed()
  {
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<JobBoardDialog>());
    await InputAsync(provider, ".job-board-form-name input", "Remote Game Jobs");
    await InputAsync(provider, ".job-board-form-url input", "https://remotegamejobs.com");
    Assert.NotEmpty(provider.FindAll(".job-board-form-feed input"));
    await InputAsync(provider, ".job-board-form-feed input", "https://remotegamejobs.com/rss");

    await provider.InvokeAsync(() => provider.Find(".mud-dialog-actions .mud-button-filled").Click());

    await reference.Result!.WaitAsync(FetchTimeout);
    var board = Assert.Single(await Service.ListAsync(null));
    Assert.Equal("https://remotegamejobs.com/rss", board.FeedUrl);
  }

  [Fact]
  public async Task Render_Edit_PreFillsFeedUrl()
  {
    var existing = await Service.CreateAsync(
      Input("Remote Game Jobs", "https://remotegamejobs.com", feedUrl: "https://remotegamejobs.com/rss"));

    var (provider, _) = await ShowDialogAsync(new DialogParameters<JobBoardDialog> { { x => x.Item, existing } });

    var field = Assert.Single(provider.FindAll(".job-board-form-feed input"));
    Assert.Equal("https://remotegamejobs.com/rss", field.GetAttribute("value"));
  }

  [Fact]
  public async Task Save_Edit_UntouchedFeedUrl_IsKept()
  {
    var existing = await Service.CreateAsync(
      Input("Remote Game Jobs", "https://remotegamejobs.com", feedUrl: "https://remotegamejobs.com/rss"));
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<JobBoardDialog> { { x => x.Item, existing } });
    await InputAsync(provider, ".job-board-form-name input", "Renamed");

    await provider.InvokeAsync(() => provider.Find(".mud-dialog-actions .mud-button-filled").Click());

    await reference.Result!.WaitAsync(FetchTimeout);
    var board = Assert.Single(await Service.ListAsync(null));
    Assert.Equal("Renamed", board.Name);
    Assert.Equal("https://remotegamejobs.com/rss", board.FeedUrl);
  }

  [Fact]
  public async Task Save_Add_InvalidFeedUrl_ShowsFeedErrorAndCreatesNothing()
  {
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<JobBoardDialog>());
    await InputAsync(provider, ".job-board-form-name input", "Remote Game Jobs");
    await InputAsync(provider, ".job-board-form-url input", "https://remotegamejobs.com");
    Assert.NotEmpty(provider.FindAll(".job-board-form-feed input"));
    await InputAsync(provider, ".job-board-form-feed input", "not a url");

    await provider.InvokeAsync(() => provider.Find(".mud-dialog-actions .mud-button-filled").Click());

    provider.WaitForAssertion(() => Assert.NotEmpty(provider.FindAll(".job-board-form-feed .mud-input-error")), FetchTimeout);
    Assert.False(reference.Result!.IsCompleted);
    Assert.Empty(await Service.ListAsync(null));
  }

  [Theory]
  [InlineData(".job-board-form-url", "https://remotegamejobs.com/jobs")]
  [InlineData(".job-board-form-feed", "https://remotegamejobs.com/rss")]
  public async Task Input_UrlField_ShowsOpenLink(string field, string url)
  {
    var (provider, _) = await ShowDialogAsync(new DialogParameters<JobBoardDialog>());

    await UrlFieldProbe.TypeAsync(provider, field, url);

    UrlFieldProbe.AssertOpens(provider, field, url);
  }

  private async Task<(IRenderedComponent<MudDialogProvider> Provider, IDialogReference Reference)> ShowDialogAsync<TDialog>(
    DialogParameters<TDialog> parameters)
    where TDialog : ComponentBase
  {
    Context.Render<MudPopoverProvider>();
    var provider = Context.Render<MudDialogProvider>();
    var dialogs = Context.Services.GetRequiredService<IDialogService>();
    var reference = await provider.InvokeAsync(() => dialogs.ShowAsync<TDialog>("Dialog", parameters));
    return (provider, reference);
  }

  // Find and trigger run on the renderer's dispatcher together: the title fetch re-renders the dialog
  // in the background, and a handler ID read from a stale element no longer exists.
  private static Task InputAsync(IRenderedComponent<MudDialogProvider> provider, string selector, string value)
  {
    return provider.InvokeAsync(() => provider.Find(selector).Input(value));
  }
}
