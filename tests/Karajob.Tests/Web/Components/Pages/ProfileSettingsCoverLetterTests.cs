using AngleSharp.Dom;
using Bunit;
using Karajob.Application.Users;
using Karajob.Domain.Users;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Web.Components.Profiles;
using Karajob.Web.Components.Pages;
using Karajob.Web.Users;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Pages;

public class ProfileSettingsCoverLetterTests : ProfileWebFixture
{
  private const string Field = ".cover-letter-instructions textarea";
  private const string FieldError = ".cover-letter-instructions .mud-input-error";

  private ISnackbar Snackbars => Context.Services.GetRequiredService<ISnackbar>();

  [Fact]
  public void Render_ShowsCoverLetterTabAfterTelegram()
  {
    var cut = RenderPage();

    cut.WaitForAssertion(() =>
    {
      var tabs = cut.FindAll(".mud-tab").Select(t => t.TextContent.Trim()).ToList();
      Assert.Equal(["General", "API token", "Telegram", "Cover letter", "Bookmarklet"], tabs);
    });
  }

  [Fact]
  public void CoverLetterTab_Opened_ShowsMultilineFieldAndSaveButton()
  {
    var cut = RenderPage();

    OpenCoverLetterTab(cut);

    cut.WaitForAssertion(() =>
    {
      Assert.Single(cut.FindAll(Field));
      Assert.Single(cut.FindAll(".cover-letter-save"));
    });
  }

  [Fact]
  public void CoverLetterTab_NoStoredValue_FieldIsEmpty()
  {
    var cut = RenderPage();

    OpenCoverLetterTab(cut);

    cut.WaitForAssertion(() => Assert.Equal("", FieldText(cut)));
  }

  [Fact]
  public async Task CoverLetterTab_StoredValue_PrefillsField()
  {
    await Users.SetCoverLetterInstructionsAsync(SeedData.OwnerId, "Keep it short.");
    var cut = RenderPage();

    OpenCoverLetterTab(cut);

    await cut.WaitForAssertionAsync(() => Assert.Equal("Keep it short.", FieldText(cut)));
  }

  [Fact]
  public async Task CoverLetterTab_SecondProfileIsCurrent_PrefillsThatProfilesValue()
  {
    var anna = await Users.CreateAsync(new UserInput("Anna", "#26a69a"));
    await Users.SetCoverLetterInstructionsAsync(SeedData.OwnerId, "Owner instructions");
    await Users.SetCoverLetterInstructionsAsync(anna.Id, "Anna instructions");
    CurrentUser.SetUser(ProfileAuthentication.CreatePrincipal(anna.Id, "Anna"));
    var cut = RenderPage();

    OpenCoverLetterTab(cut);

    await cut.WaitForAssertionAsync(() => Assert.Equal("Anna instructions", FieldText(cut)));
  }

  [Fact]
  public async Task Save_NewText_PersistsItTrimmed()
  {
    var cut = RenderPage();
    OpenCoverLetterTab(cut);

    EnterText(cut, "  Keep it short.  ");
    cut.Find(".cover-letter-save").Click();

    await cut.WaitForAssertionAsync(async () =>
      Assert.Equal("Keep it short.", await Users.GetCoverLetterInstructionsAsync(SeedData.OwnerId)));
  }

  [Fact]
  public void Save_ValidText_ShowsSuccessSnackbar()
  {
    var cut = RenderPage();
    OpenCoverLetterTab(cut);

    EnterText(cut, "Keep it short.");
    cut.Find(".cover-letter-save").Click();

    cut.WaitForAssertion(() =>
    {
      var snackbar = Assert.Single(Snackbars.ShownSnackbars);
      Assert.Equal(Severity.Success, snackbar.Severity);
    });
  }

  [Fact]
  public async Task Save_BlankText_ClearsStoredValue()
  {
    await Users.SetCoverLetterInstructionsAsync(SeedData.OwnerId, "Keep it short.");
    var cut = RenderPage();
    OpenCoverLetterTab(cut);

    EnterText(cut, "   ");
    cut.Find(".cover-letter-save").Click();

    await cut.WaitForAssertionAsync(async () =>
      Assert.Null(await Users.GetCoverLetterInstructionsAsync(SeedData.OwnerId)));
  }

  [Fact]
  public async Task Save_CurrentProfile_DoesNotChangeOtherProfile()
  {
    var anna = await Users.CreateAsync(new UserInput("Anna", "#26a69a"));
    await Users.SetCoverLetterInstructionsAsync(anna.Id, "Anna instructions");
    var cut = RenderPage();
    OpenCoverLetterTab(cut);

    EnterText(cut, "Owner instructions");
    cut.Find(".cover-letter-save").Click();

    await cut.WaitForAssertionAsync(async () =>
      Assert.Equal("Owner instructions", await Users.GetCoverLetterInstructionsAsync(SeedData.OwnerId)));
    Assert.Equal("Anna instructions", await Users.GetCoverLetterInstructionsAsync(anna.Id));
  }

  [Fact]
  public async Task Save_TooLongText_ShowsFieldErrorAndSavesNothing()
  {
    await Users.SetCoverLetterInstructionsAsync(SeedData.OwnerId, "Keep it short.");
    var cut = RenderPage();
    OpenCoverLetterTab(cut);

    EnterText(cut, new string('a', User.MaxCoverLetterInstructionsLength + 1));
    cut.Find(".cover-letter-save").Click();

    cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(FieldError)));
    Assert.Equal("Keep it short.", await Users.GetCoverLetterInstructionsAsync(SeedData.OwnerId));
    Assert.Empty(Snackbars.ShownSnackbars);
  }

  private static string FieldText(IRenderedComponent<ProfileSettings> cut)
  {
    var textarea = cut.Find(Field);
    return textarea.GetAttribute("value") ?? textarea.TextContent.TrimStart('\r', '\n');
  }

  // MudBlazor attaches oninput only when the field is Immediate and onchange only when it is not.
  private static void EnterText(IRenderedComponent<ProfileSettings> cut, string text)
  {
    var textarea = cut.WaitForElement(Field);
    if (textarea.HasAttribute("blazor:oninput"))
    {
      textarea.Input(text);
    }
    else
    {
      textarea.Change(text);
    }
  }

  private static void OpenCoverLetterTab(IRenderedComponent<ProfileSettings> cut)
  {
    cut.WaitForAssertion(() => Assert.Contains(cut.FindAll(".mud-tab"), IsCoverLetterTab));
    cut.FindAll(".mud-tab").First(IsCoverLetterTab).Click();
    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".profile-save")));
  }

  private static bool IsCoverLetterTab(IElement tab)
  {
    return tab.TextContent.Trim() == "Cover letter";
  }

  private IRenderedComponent<ProfileSettings> RenderPage()
  {
    Context.Render<MudPopoverProvider>();
    return Context.Render<ProfileSettings>();
  }
}
