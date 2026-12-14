using Bunit;
using Karajob.Application.Vacancies;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Components.Vacancies;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Vacancies;

public class QuickAddFormDescriptionTests : VacancyWebFixture
{
  private const string Url = "https://example.com/jobs/1";
  private const string PageText = "We make games.";
  private const string Field = ".quick-add-description textarea";
  private const string SaveButton = ".quick-add-save-description";

  private IRenderedComponent<MudDialogProvider> _dialogs = null!;

  [Fact]
  public void Render_NoInitialDescription_HidesDescriptionField()
  {
    var cut = RenderForm(null);

    Assert.Empty(cut.FindAll(".quick-add-description"));
  }

  [Fact]
  public void Render_InitialDescription_ShowsPrefilledMultilineField()
  {
    var cut = RenderForm(PageText);

    Assert.Equal(PageText, cut.Find(Field).TextContent.Trim());
  }

  [Fact]
  public async Task Submit_InitialDescription_SavesIt()
  {
    var cut = RenderForm(PageText);

    await ClickAsync(cut, ".quick-add-submit");

    await cut.WaitForAssertionAsync(
      async () => Assert.Equal(PageText, await StoredDescriptionOfOnlyVacancyAsync()),
      TimeSpan.FromSeconds(3));
  }

  [Fact]
  public async Task Submit_EditedDescription_SavesEditedText()
  {
    var cut = RenderForm(PageText);
    await EnterDescriptionAsync(cut, "Edited by hand");

    await ClickAsync(cut, ".quick-add-submit");

    await cut.WaitForAssertionAsync(
      async () => Assert.Equal("Edited by hand", await StoredDescriptionOfOnlyVacancyAsync()),
      TimeSpan.FromSeconds(3));
  }

  [Fact]
  public async Task Submit_ClearedDescription_SavesNoDescription()
  {
    var cut = RenderForm(PageText);
    await EnterDescriptionAsync(cut, string.Empty);

    await ClickAsync(cut, ".quick-add-submit");

    await cut.WaitForAssertionAsync(
      async () => Assert.Null(await StoredDescriptionOfOnlyVacancyAsync()),
      TimeSpan.FromSeconds(3));
  }

  [Fact]
  public async Task Existing_CardWithoutDescription_KeepsFieldAndShowsSaveButton()
  {
    await Vacancies.CreateAsync(Input(Url));

    var cut = RenderExistingForm(PageText);

    Assert.Equal(PageText, cut.Find(Field).TextContent.Trim());
    Assert.Single(cut.FindAll(SaveButton));
  }

  [Fact]
  public async Task Existing_CardWithDescription_HidesFieldAndSaveButton()
  {
    await Vacancies.CreateAsync(Input(Url) with { Description = "Original" });

    var cut = RenderExistingForm(PageText);

    Assert.Empty(cut.FindAll(".quick-add-description"));
    Assert.Empty(cut.FindAll(SaveButton));
  }

  [Fact]
  public async Task Existing_NoInitialDescription_HidesFieldAndSaveButton()
  {
    await Vacancies.CreateAsync(Input(Url));

    var cut = RenderExistingForm(null);

    Assert.Empty(cut.FindAll(".quick-add-description"));
    Assert.Empty(cut.FindAll(SaveButton));
  }

  [Fact]
  public async Task SaveDescription_Clicked_SavesItAndOpensCard()
  {
    var id = (await Vacancies.CreateAsync(Input(Url))).Id;
    var opened = new List<Guid>();
    var cut = RenderExistingForm(PageText, opened.Add);

    await ClickAsync(cut, SaveButton);

    AssertNavigatedToCard(cut, id);
    Assert.Equal([id], opened);
    Assert.Equal(PageText, (await LoadAsync(id)).Description);
  }

  [Fact]
  public async Task SaveDescription_EditedText_SavesEditedText()
  {
    var id = (await Vacancies.CreateAsync(Input(Url))).Id;
    var cut = RenderExistingForm(PageText);
    await EnterDescriptionAsync(cut, "Edited by hand");

    await ClickAsync(cut, SaveButton);

    AssertNavigatedToCard(cut, id);
    Assert.Equal("Edited by hand", (await LoadAsync(id)).Description);
  }

  [Fact]
  public async Task SaveDescription_CardGotOneMeanwhile_KeepsItAndWarns()
  {
    var id = (await Vacancies.CreateAsync(Input(Url))).Id;
    var cut = RenderExistingForm(PageText);
    await MutateAsync(id, v => v.Description = "Original");

    await ClickAsync(cut, SaveButton);

    cut.WaitForAssertion(() =>
    {
      var snackbar = Assert.Single(Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
      Assert.Equal(Severity.Warning, snackbar.Severity);
    });
    Assert.Equal("Original", (await LoadAsync(id)).Description);
  }

  [Fact]
  public async Task SaveDescription_ClearedField_DisablesButton()
  {
    await Vacancies.CreateAsync(Input(Url));
    var cut = RenderExistingForm(PageText);

    await EnterDescriptionAsync(cut, string.Empty);

    cut.WaitForAssertion(() => Assert.True(cut.Find(SaveButton).HasAttribute("disabled")));
  }

  [Fact]
  public async Task Open_CardWithoutDescription_DoesNotSaveIt()
  {
    var id = (await Vacancies.CreateAsync(Input(Url))).Id;
    var cut = RenderExistingForm(PageText);

    await ClickAsync(cut, ".quick-add-open");

    AssertNavigatedToCard(cut, id);
    Assert.Null((await LoadAsync(id)).Description);
  }

  [Fact]
  public async Task ReturnToInbox_CardWithoutDescription_SavesDescription()
  {
    var id = await CreateDismissedAsync(null);
    var cut = RenderExistingForm(PageText);

    await ClickAsync(cut, ".quick-add-return");

    await cut.WaitForAssertionAsync(
      async () =>
      {
        var stored = await LoadAsync(id);
        Assert.Equal(VacancyStage.Inbox, stored.Stage);
        Assert.Equal(PageText, stored.Description);
      },
      TimeSpan.FromSeconds(3));
  }

  [Fact]
  public async Task ReturnToInbox_CardWithDescription_KeepsIt()
  {
    var id = await CreateDismissedAsync("Original");
    var cut = RenderExistingForm(PageText);

    await ClickAsync(cut, ".quick-add-return");

    await cut.WaitForAssertionAsync(
      async () => Assert.Equal(VacancyStage.Inbox, (await LoadAsync(id)).Stage),
      TimeSpan.FromSeconds(3));
    Assert.Equal("Original", (await LoadAsync(id)).Description);
  }

  [Fact]
  public async Task Reopen_CardWithoutDescription_SavesDescription()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Closed, trackId, Url);
    var cut = RenderExistingForm(PageText);

    await ClickAsync(cut, ".quick-add-reopen");
    _dialogs.WaitForElement(".reopen-submit");
    await _dialogs.InvokeAsync(() => _dialogs.Find(".reopen-submit").Click());

    AssertNavigatedToCard(cut, id);
    var stored = await LoadAsync(id);
    Assert.Equal(VacancyStage.Applied, stored.Stage);
    Assert.Equal(PageText, stored.Description);
  }

  [Fact]
  public async Task Reopen_CardWithDescription_KeepsIt()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Closed, trackId, Url);
    await MutateAsync(id, v => v.Description = "Original");
    var cut = RenderExistingForm(PageText);

    await ClickAsync(cut, ".quick-add-reopen");
    _dialogs.WaitForElement(".reopen-submit");
    await _dialogs.InvokeAsync(() => _dialogs.Find(".reopen-submit").Click());

    AssertNavigatedToCard(cut, id);
    Assert.Equal("Original", (await LoadAsync(id)).Description);
  }

  private IRenderedComponent<QuickAddForm> RenderForm(string? description, Action<Guid>? openingCard = null)
  {
    Context.Render<MudPopoverProvider>();
    _dialogs = Context.Render<MudDialogProvider>();
    var cut = Context.Render<QuickAddForm>(parameters => parameters
      .Add(f => f.InitialUrl, Url)
      .Add(f => f.InitialTitle, "Unity Dev")
      .Add(f => f.InitialDescription, description)
      .Add(f => f.AutoFocus, false)
      .Add(f => f.OpeningCard, id => openingCard?.Invoke(id)));
    cut.WaitForElement(".quick-add-url input");
    return cut;
  }

  private IRenderedComponent<QuickAddForm> RenderExistingForm(string? description, Action<Guid>? openingCard = null)
  {
    var cut = RenderForm(description, openingCard);
    cut.WaitForElement(".quick-add-existing", TimeSpan.FromSeconds(3));
    return cut;
  }

  private async Task<Guid> CreateDismissedAsync(string? description)
  {
    var vacancy = await Vacancies.CreateAsync(Input(Url) with { Description = description });
    await Vacancies.DismissAsync(vacancy.Id, new DismissInput(DismissReason.WrongStack, null));
    return vacancy.Id;
  }

  private async Task<Vacancy> LoadAsync(Guid vacancyId)
  {
    await using var context = Database.CreateContext(SeedData.OwnerId);
    return await context.Vacancies.SingleAsync(v => v.Id == vacancyId);
  }

  private async Task<string?> StoredDescriptionOfOnlyVacancyAsync()
  {
    await using var context = Database.CreateContext(SeedData.OwnerId);
    return (await context.Vacancies.SingleAsync()).Description;
  }

  private void AssertNavigatedToCard(IRenderedComponent<QuickAddForm> cut, Guid vacancyId)
  {
    var navigation = Context.Services.GetRequiredService<NavigationManager>();
    cut.WaitForAssertion(
      () => Assert.EndsWith($"/vacancies/{vacancyId}", navigation.Uri, StringComparison.OrdinalIgnoreCase),
      TimeSpan.FromSeconds(3));
  }

  // MudBlazor attaches oninput only when the field is Immediate and onchange only when it is not.
  private static Task EnterDescriptionAsync(IRenderedComponent<QuickAddForm> cut, string text)
  {
    return cut.InvokeAsync(() =>
    {
      var textarea = cut.Find(Field);
      if (textarea.HasAttribute("blazor:oninput"))
      {
        textarea.Input(text);
      }
      else
      {
        textarea.Change(text);
      }
    });
  }

  private static Task ClickAsync(IRenderedComponent<QuickAddForm> cut, string selector)
  {
    return cut.InvokeAsync(() => cut.Find(selector).Click());
  }
}
