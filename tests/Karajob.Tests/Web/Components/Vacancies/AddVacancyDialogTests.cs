using Bunit;
using Karajob.Application.Companies;
using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Web.Components.Shared;
using Karajob.Web.Components.Vacancies;
using Karajob.Web.Vacancies;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Vacancies;

public class AddVacancyDialogTests : VacancyWebFixture
{
  private const string ExistingUrl = "https://example.com/jobs/1";

  [Fact]
  public async Task Submit_ValidUrl_CreatesInboxVacancyAndClosesDialog()
  {
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-url input", "https://example.com/jobs/7");

    await ClickAsync(provider, ".quick-add-submit");

    var result = await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    Assert.False(result!.Canceled);
    var item = Assert.Single(await Vacancies.ListAsync(VacancyStage.Inbox));
    Assert.Equal("https://example.com/jobs/7", item.Url);
  }

  [Fact]
  public async Task Submit_WithNote_StoresNote()
  {
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-url input", "https://example.com/jobs/7");
    await InputAsync(provider, ".quick-add-note textarea", "from a friend");

    await ClickAsync(provider, ".quick-add-submit");

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    var item = Assert.Single(await Vacancies.ListAsync(VacancyStage.Inbox));
    var found = await Vacancies.FindAsync(item.Id);
    Assert.Equal("from a friend", found!.Notes);
  }

  [Fact]
  public async Task Submit_ValidUrl_RaisesInboxChangedAndShowsSnackbar()
  {
    var changed = 0;
    Context.Services.GetRequiredService<InboxNotifier>().Changed += () => changed++;
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-url input", "https://example.com/jobs/7");

    await ClickAsync(provider, ".quick-add-submit");

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    Assert.Equal(1, changed);
    Assert.NotEmpty(Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
  }

  [Fact]
  public async Task Submit_InvalidUrl_ShowsErrorKeepsDialogOpenAndCreatesNothing()
  {
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-url input", "not a url");

    await ClickAsync(provider, ".quick-add-submit");

    provider.WaitForAssertion(() => Assert.NotEmpty(provider.FindAll(".quick-add-url .mud-input-error")));
    Assert.False(reference.Result!.IsCompleted);
    Assert.Empty(await Vacancies.ListAsync(VacancyStage.Inbox));
  }

  [Fact]
  public async Task Submit_ExistingUrlBeforeLookupFinished_ShowsExistingVacancyAndKeepsDialogOpen()
  {
    await Vacancies.CreateAsync(Input(ExistingUrl));
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    var navigation = Context.Services.GetRequiredService<NavigationManager>();
    var before = navigation.Uri;
    await InputAsync(provider, ".quick-add-url input", "https://www.example.com/jobs/1?utm_source=x");

    await ClickAsync(provider, ".quick-add-submit");

    provider.WaitForElement(".quick-add-existing", TimeSpan.FromSeconds(3));
    Assert.False(reference.Result!.IsCompleted);
    Assert.Equal(before, navigation.Uri);
    Assert.Single(await Vacancies.ListAsync(VacancyStage.Inbox));
  }

  [Fact]
  public async Task UrlEntered_ExistingVacancy_ShowsTitleCompanyAndStage()
  {
    var company = await Companies.CreateAsync(new CompanyInput("pixel-forge", "Pixel Forge", null, null, [], [], []));
    var trackId = await CreateTrackAsync();
    var vacancy = await Vacancies.CreateAsync(
      Input(ExistingUrl, companyId: company.Id, trackIds: [trackId], title: "Senior Unity Dev"));
    await Vacancies.MoveToBoardAsync(vacancy.Id, [trackId]);

    var (provider, _) = await ShowExistingAsync();

    var panel = provider.Find(".quick-add-existing");
    Assert.Contains("Senior Unity Dev", panel.TextContent);
    Assert.Contains("Pixel Forge", panel.TextContent);
    Assert.Contains(VacancyText.Stage(VacancyStage.Targeted), panel.TextContent);
  }

  [Fact]
  public async Task UrlEntered_ExistingVacancyWithoutTitle_ShowsItsUrl()
  {
    await Vacancies.CreateAsync(Input(ExistingUrl));

    var (provider, _) = await ShowExistingAsync();

    Assert.Contains(ExistingUrl, provider.Find(".quick-add-existing").TextContent);
  }

  [Fact]
  public async Task UrlEntered_ExistingVacancy_HidesTitleAndAddButtonButKeepsNote()
  {
    await Vacancies.CreateAsync(Input(ExistingUrl));

    var (provider, _) = await ShowExistingAsync();

    Assert.Empty(provider.FindAll(".quick-add-title"));
    Assert.Empty(provider.FindAll(".quick-add-submit"));
    Assert.NotEmpty(provider.FindAll(".quick-add-note"));
  }

  [Fact]
  public async Task UrlEntered_ExistingVacancy_DoesNotFetchPageTitle()
  {
    await Vacancies.CreateAsync(Input(ExistingUrl));
    TitleReader.RequestedUrls.Clear();

    await ShowExistingAsync();

    await Task.Delay(800);
    Assert.Empty(TitleReader.RequestedUrls);
  }

  [Fact]
  public async Task UrlEntered_ExistingVacancyAfterTitleTypedByHand_ShowsPanel()
  {
    await Vacancies.CreateAsync(Input(ExistingUrl));
    var (provider, _) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-title input", "Mine");

    await InputAsync(provider, ".quick-add-url input", ExistingUrl);

    provider.WaitForElement(".quick-add-existing", TimeSpan.FromSeconds(3));
  }

  [Fact]
  public async Task UrlChanged_FromExistingToUnknown_RemovesPanelAndRestoresTitleAndAddButton()
  {
    await Vacancies.CreateAsync(Input(ExistingUrl));
    var (provider, _) = await ShowExistingAsync();

    await InputAsync(provider, ".quick-add-url input", "https://example.com/jobs/2");

    provider.WaitForAssertion(
      () =>
      {
        Assert.Empty(provider.FindAll(".quick-add-existing"));
        Assert.NotEmpty(provider.FindAll(".quick-add-title"));
        Assert.NotEmpty(provider.FindAll(".quick-add-submit"));
      },
      TimeSpan.FromSeconds(3));
  }

  [Theory]
  [InlineData(VacancyStage.Inbox, false, false, true)]
  [InlineData(VacancyStage.Targeted, false, false, true)]
  [InlineData(VacancyStage.Preparing, false, false, true)]
  [InlineData(VacancyStage.Applied, false, false, true)]
  [InlineData(VacancyStage.Interviewing, false, false, true)]
  [InlineData(VacancyStage.Closed, false, true, false)]
  [InlineData(VacancyStage.Dismissed, true, false, false)]
  public async Task Panel_WithTypedNote_ShowsButtonsForStage(VacancyStage stage, bool canReturn, bool canReopen, bool canAddNote)
  {
    await CreateAtStageAsync(stage);
    var (provider, _) = await ShowExistingAsync();

    await InputAsync(provider, ".quick-add-note textarea", "a note");

    provider.WaitForAssertion(() =>
    {
      Assert.Single(provider.FindAll(".quick-add-open"));
      Assert.Equal(canReturn, provider.FindAll(".quick-add-return").Count == 1);
      Assert.Equal(canReopen, provider.FindAll(".quick-add-reopen").Count == 1);
      Assert.Equal(canAddNote, provider.FindAll(".quick-add-add-note").Count == 1);
    });
  }

  [Theory]
  [InlineData(VacancyStage.Inbox)]
  [InlineData(VacancyStage.Targeted)]
  [InlineData(VacancyStage.Preparing)]
  [InlineData(VacancyStage.Applied)]
  [InlineData(VacancyStage.Interviewing)]
  public async Task Panel_WithoutNote_HidesAddNoteButton(VacancyStage stage)
  {
    await CreateAtStageAsync(stage);

    var (provider, _) = await ShowExistingAsync();

    Assert.Single(provider.FindAll(".quick-add-open"));
    Assert.Empty(provider.FindAll(".quick-add-add-note"));
  }

  [Fact]
  public async Task Open_ExistingVacancyWithTypedNote_NavigatesToCardClosesDialogAndWritesNothing()
  {
    var id = await CreateAtStageAsync(VacancyStage.Dismissed);
    var eventCount = (await LoadAsync(id)).Events.Count;
    var (provider, reference) = await ShowExistingAsync();
    await InputAsync(provider, ".quick-add-note textarea", "not to be saved");

    await ClickAsync(provider, ".quick-add-open");

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    AssertNavigatedToCard(provider, id);
    var stored = await LoadAsync(id);
    Assert.Equal(VacancyStage.Dismissed, stored.Stage);
    Assert.Null(stored.Notes);
    Assert.Equal(eventCount, stored.Events.Count);
  }

  [Fact]
  public async Task ReturnToInbox_DismissedVacancy_ReturnsItWithNoteAndClosesDialog()
  {
    var id = await CreateAtStageAsync(VacancyStage.Dismissed);
    var changed = 0;
    Context.Services.GetRequiredService<InboxNotifier>().Changed += () => changed++;
    var (provider, reference) = await ShowExistingAsync();
    await InputAsync(provider, ".quick-add-note textarea", "second chance");

    await ClickAsync(provider, ".quick-add-return");

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    var stored = await LoadAsync(id);
    Assert.Equal(VacancyStage.Inbox, stored.Stage);
    Assert.Equal("second chance", Assert.Single(stored.Events, e => e.Type == ApplicationEventType.Note).Note);
    Assert.Equal(1, changed);
    Assert.NotEmpty(Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
  }

  [Fact]
  public async Task ReturnToInbox_StageChangedMeanwhile_ShowsErrorAndCurrentStage()
  {
    var trackId = await CreateTrackAsync();
    var id = (await Vacancies.CreateAsync(Input(ExistingUrl, trackIds: [trackId]))).Id;
    await Vacancies.DismissAsync(id, new DismissInput(DismissReason.WrongStack, null));
    var (provider, reference) = await ShowExistingAsync();
    await MutateAsync(id, v => v.MoveTo(VacancyStage.Targeted, DateTime.UtcNow));

    await ClickAsync(provider, ".quick-add-return");

    provider.WaitForAssertion(
      () =>
      {
        Assert.Empty(provider.FindAll(".quick-add-return"));
        Assert.Contains(VacancyText.Stage(VacancyStage.Targeted), provider.Find(".quick-add-existing").TextContent);
        Assert.True(
          provider.FindAll(".mud-alert").Count > 0
          || Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars.Any(s => s.Severity == Severity.Error));
      },
      TimeSpan.FromSeconds(3));
    Assert.False(reference.Result!.IsCompleted);
    Assert.Equal(VacancyStage.Targeted, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task Reopen_ClosedVacancy_ReopensThroughDialogWithNoteAndNavigatesToCard()
  {
    var id = await CreateAtStageAsync(VacancyStage.Closed);
    var (provider, _) = await ShowExistingAsync();
    await InputAsync(provider, ".quick-add-note textarea", "they wrote back");

    await ClickAsync(provider, ".quick-add-reopen");
    provider.WaitForElement(".reopen-submit");
    await ClickAsync(provider, ".reopen-submit");

    AssertNavigatedToCard(provider, id);
    var stored = await LoadAsync(id);
    Assert.Equal(VacancyStage.Applied, stored.Stage);
    Assert.Equal("they wrote back", Assert.Single(stored.Events, e => e.Type == ApplicationEventType.Note).Note);
  }

  [Fact]
  public async Task Reopen_VacancyClosedFromInterviewing_PreselectsInterviewing()
  {
    var id = await CreateAtStageAsync(VacancyStage.Interviewing);
    await MutateAsync(id, v => v.Close(ApplicationOutcome.Ghosted, DateTime.UtcNow));
    var (provider, _) = await ShowExistingAsync();

    await ClickAsync(provider, ".quick-add-reopen");
    provider.WaitForElement(".reopen-submit");
    await ClickAsync(provider, ".reopen-submit");

    AssertNavigatedToCard(provider, id);
    Assert.Equal(VacancyStage.Interviewing, (await LoadAsync(id)).Stage);
  }

  [Fact]
  public async Task AddNote_ExistingVacancy_SavesTimelineNoteAndNavigatesToCard()
  {
    var id = await CreateAtStageAsync(VacancyStage.Applied);
    var (provider, _) = await ShowExistingAsync();
    await InputAsync(provider, ".quick-add-note textarea", "recruiter pinged");

    provider.WaitForElement(".quick-add-add-note");
    await ClickAsync(provider, ".quick-add-add-note");

    AssertNavigatedToCard(provider, id);
    var stored = await LoadAsync(id);
    Assert.Equal(VacancyStage.Applied, stored.Stage);
    Assert.Equal("recruiter pinged", Assert.Single(stored.Events, e => e.Type == ApplicationEventType.Note).Note);
  }

  [Fact]
  public async Task UrlEntered_FetchesTitleIntoField()
  {
    TitleReader.Title = "Senior Unity Dev";
    var (provider, _) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());

    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-url input", "https://example.com/jobs/7");

    provider.WaitForAssertion(
      () => Assert.Equal("Senior Unity Dev", provider.Find(".quick-add-title input").GetAttribute("value")),
      TimeSpan.FromSeconds(3));
  }

  [Fact]
  public async Task TitleEditedByHand_UrlChanged_KeepsTypedTitle()
  {
    TitleReader.Title = "First";
    var (provider, _) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-url input", "https://example.com/jobs/1");
    provider.WaitForAssertion(
      () => Assert.Equal("First", provider.Find(".quick-add-title input").GetAttribute("value")),
      TimeSpan.FromSeconds(3));
    await InputAsync(provider, ".quick-add-title input", "Mine");
    TitleReader.Title = "Second";

    await InputAsync(provider, ".quick-add-url input", "https://example.com/jobs/2");

    await Task.Delay(1000);
    provider.Render();
    Assert.Equal("Mine", provider.Find(".quick-add-title input").GetAttribute("value"));
    Assert.DoesNotContain("https://example.com/jobs/2", TitleReader.RequestedUrls);
  }

  [Fact]
  public async Task Submit_EditedTitle_StoresTypedTitle()
  {
    TitleReader.Title = "From page";
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-url input", "https://example.com/jobs/7");
    provider.WaitForAssertion(
      () => Assert.Equal("From page", provider.Find(".quick-add-title input").GetAttribute("value")),
      TimeSpan.FromSeconds(3));
    await InputAsync(provider, ".quick-add-title input", "Edited");

    await ClickAsync(provider, ".quick-add-submit");

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    var item = Assert.Single(await Vacancies.ListAsync(VacancyStage.Inbox));
    Assert.Equal("Edited", item.Title);
  }

  [Fact]
  public async Task Submit_FetchedTitle_StoresItWithoutReadingPageAgain()
  {
    TitleReader.Title = "From page";
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-url input", "https://example.com/jobs/7");
    provider.WaitForAssertion(
      () => Assert.Equal("From page", provider.Find(".quick-add-title input").GetAttribute("value")),
      TimeSpan.FromSeconds(3));

    await ClickAsync(provider, ".quick-add-submit");

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    var item = Assert.Single(await Vacancies.ListAsync(VacancyStage.Inbox));
    Assert.Equal("From page", item.Title);
    Assert.Single(TitleReader.RequestedUrls);
  }

  [Fact]
  public async Task Submit_LinkChangedToPageWithoutTitle_DoesNotKeepPreviousTitle()
  {
    TitleReader.Title = "First";
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-url input", "https://example.com/jobs/1");
    provider.WaitForAssertion(
      () => Assert.Equal("First", provider.Find(".quick-add-title input").GetAttribute("value")),
      TimeSpan.FromSeconds(3));
    TitleReader.Title = null;

    await InputAsync(provider, ".quick-add-url input", "https://example.com/jobs/2");
    await ClickAsync(provider, ".quick-add-submit");

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    var item = Assert.Single(await Vacancies.ListAsync(VacancyStage.Inbox));
    Assert.Equal("https://example.com/jobs/2", item.Url);
    Assert.Null(item.Title);
  }

  [Fact]
  public async Task Submit_EmptyTitle_StoresReaderTitle()
  {
    TitleReader.Title = "From page";
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-url input", "https://example.com/jobs/7");
    await InputAsync(provider, ".quick-add-title input", string.Empty);

    await ClickAsync(provider, ".quick-add-submit");

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    var item = Assert.Single(await Vacancies.ListAsync(VacancyStage.Inbox));
    Assert.Equal("From page", item.Title);
  }

  [Fact]
  public async Task UrlInvalid_NoErrorUntilSubmit()
  {
    var (provider, _) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-url input", "not a url");

    await Task.Delay(800);

    provider.Render();
    Assert.Empty(provider.FindAll(".quick-add-url .mud-input-error"));
    Assert.Empty(TitleReader.RequestedUrls);
  }

  [Fact]
  public async Task Open_FocusesUrlInputExplicitly()
  {
    var (provider, _) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");

    var focused = ExplicitFocusTargets();

    Assert.Contains(ElementReferenceId(provider, ".quick-add-url input"), focused);
  }

  [Fact]
  public async Task Open_DoesNotFocusTitleOrNoteInputs()
  {
    var (provider, _) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");

    var focused = ExplicitFocusTargets();

    Assert.DoesNotContain(ElementReferenceId(provider, ".quick-add-title input"), focused);
    Assert.DoesNotContain(ElementReferenceId(provider, ".quick-add-note textarea"), focused);
  }

  [Fact]
  public async Task Open_SecondTime_FocusesUrlInputAgain()
  {
    var (provider, firstReference) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await provider.InvokeAsync(() => firstReference.Close());
    provider.WaitForState(() => provider.FindAll(".quick-add-url input").Count == 0);
    var dialogs = Context.Services.GetRequiredService<IDialogService>();

    await provider.InvokeAsync(() => dialogs.ShowAsync<AddVacancyDialog>("Dialog"));
    provider.WaitForElement(".quick-add-url input");

    Assert.Contains(ElementReferenceId(provider, ".quick-add-url input"), ExplicitFocusTargets());
  }

  [Fact]
  public async Task Open_DialogFocusTrapDoesNotTakeFocus()
  {
    var (provider, _) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");

    Assert.Equal([ElementReferenceId(provider, ".quick-add-url input")], ExplicitFocusTargets());
  }

  [Fact]
  public async Task Input_Url_ShowsUrlFieldOpenLink()
  {
    var (provider, _) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());

    await UrlFieldProbe.TypeAsync(provider, ".quick-add-url", "https://example.com/jobs/7");

    UrlFieldProbe.AssertOpens(provider, ".quick-add-url", "https://example.com/jobs/7");
  }

  private async Task<Guid> CreateAtStageAsync(VacancyStage stage)
  {
    if (stage == VacancyStage.Inbox)
    {
      return (await Vacancies.CreateAsync(Input(ExistingUrl))).Id;
    }

    if (stage == VacancyStage.Dismissed)
    {
      var vacancy = await Vacancies.CreateAsync(Input(ExistingUrl));
      await Vacancies.DismissAsync(vacancy.Id, new DismissInput(DismissReason.WrongStack, null));
      return vacancy.Id;
    }

    var trackId = await CreateTrackAsync();
    return await CreateOnBoardAsync(stage, trackId, ExistingUrl);
  }

  private async Task<(IRenderedComponent<MudDialogProvider> Provider, IDialogReference Reference)> ShowExistingAsync()
  {
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<AddVacancyDialog>());
    provider.WaitForElement(".quick-add-url input");
    await InputAsync(provider, ".quick-add-url input", ExistingUrl);
    provider.WaitForElement(".quick-add-existing", TimeSpan.FromSeconds(3));
    return (provider, reference);
  }

  private async Task<Vacancy> LoadAsync(Guid vacancyId)
  {
    await using var context = Database.CreateContext(SeedData.OwnerId);
    return await context.Vacancies.Include(v => v.Events).SingleAsync(v => v.Id == vacancyId);
  }

  private void AssertNavigatedToCard(IRenderedComponent<MudDialogProvider> provider, Guid vacancyId)
  {
    var navigation = Context.Services.GetRequiredService<NavigationManager>();
    provider.WaitForAssertion(
      () => Assert.EndsWith($"/vacancies/{vacancyId}", navigation.Uri, StringComparison.OrdinalIgnoreCase),
      TimeSpan.FromSeconds(3));
  }

  // Keeps only explicit FocusAsync() calls (preventScroll=false), not the dialog's own focus handling.
  private HashSet<string> ExplicitFocusTargets()
  {
    return Context.JSInterop.Invocations
      .Where(i => i.Identifier == "Blazor._internal.domWrapper.focus" && i.Arguments[1] is false)
      .Select(i => ((ElementReference)i.Arguments[0]!).Id)
      .ToHashSet();
  }

  private static string ElementReferenceId(IRenderedComponent<MudDialogProvider> provider, string selector)
  {
    return provider.Find(selector).GetAttribute("blazor:elementreference")!;
  }

  // Find and trigger run on the renderer's dispatcher together: the title fetch re-renders the dialog
  // in the background, and a handler ID read from a stale element no longer exists.
  private static Task InputAsync(IRenderedComponent<MudDialogProvider> provider, string selector, string value)
  {
    return provider.InvokeAsync(() => provider.Find(selector).Input(value));
  }

  private static Task ClickAsync(IRenderedComponent<MudDialogProvider> provider, string selector)
  {
    return provider.InvokeAsync(() => provider.Find(selector).Click());
  }
}
