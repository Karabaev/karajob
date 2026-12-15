using Bunit;
using Karajob.Web.Components.Vacancies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Vacancies;

public class CoverLetterDialogTests : VacancyWebFixture
{
  private const string Letter = "Hello,\nI am a Unity developer.";

  [Fact]
  public async Task Render_NoApplication_ShowsDraftInMarkdownEditor()
  {
    var (provider, _) = await ShowAsync(draft: "Dear team,\nDraft", sentLetter: null, hasApplication: false);

    provider.WaitForAssertion(() =>
    {
      Assert.Contains("Dear team,\nDraft", provider.Find(".markdown-field textarea").TextContent);
      Assert.Empty(provider.FindAll(".commit-field-toolbar"));
      Assert.Empty(provider.FindAll(".cover-letter-text"));
    });
  }

  [Fact]
  public async Task Render_NoApplicationAndNoDraft_ShowsEmptyEditor()
  {
    var (provider, _) = await ShowAsync(draft: null, sentLetter: null, hasApplication: false);

    provider.WaitForAssertion(() => Assert.Equal(string.Empty, provider.Find(".markdown-field textarea").TextContent.Trim()));
  }

  [Fact]
  public async Task Save_DraftEdited_ClosesDialogOkWithNewText()
  {
    var (provider, reference) = await ShowAsync("old", null, false);
    provider.WaitForElement(".markdown-field textarea").Input("New draft\nsecond line");
    provider.WaitForElement(".commit-field-toolbar");

    provider.Find(".commit-field-save").Click();

    var result = await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    Assert.False(result!.Canceled);
    Assert.Equal("New draft\nsecond line", result.Data);
  }

  [Fact]
  public async Task Cancel_DraftEdited_ClosesDialogCanceled()
  {
    var (provider, reference) = await ShowAsync("old", null, false);
    provider.WaitForElement(".markdown-field textarea").Input("New draft");
    provider.WaitForElement(".commit-field-toolbar");

    provider.Find(".commit-field-cancel").Click();

    var result = await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    Assert.True(result!.Canceled);
  }

  [Fact]
  public async Task Render_NoApplication_DoesNotCloseUntilSaveOrCancel()
  {
    var (provider, reference) = await ShowAsync("old", null, false);

    provider.WaitForElement(".markdown-field");

    Assert.False(reference.Result!.IsCompleted);
  }

  [Fact]
  public async Task Render_HasApplicationWithLetter_ShowsSentLetterReadOnly()
  {
    var (provider, _) = await ShowAsync("ignored draft", Letter, true);

    provider.WaitForAssertion(() =>
    {
      var text = provider.Find(".cover-letter-text").TextContent;
      Assert.Contains("Hello,", text);
      Assert.Contains("I am a Unity developer.", text);
      Assert.NotEmpty(provider.FindAll(".cover-letter-copy"));
      Assert.Empty(provider.FindAll(".cover-letter-empty"));
      Assert.Empty(provider.FindAll(".markdown-field"));
      Assert.Empty(provider.FindAll("textarea"));
      Assert.Empty(provider.FindAll(".commit-field-save"));
    });
  }

  [Fact]
  public async Task Render_HasApplicationWithoutLetter_ShowsPlaceholderAndNoCopyButton()
  {
    var (provider, _) = await ShowAsync("draft", null, true);

    provider.WaitForAssertion(() =>
    {
      Assert.Contains("No cover letter", provider.Find(".cover-letter-empty").TextContent);
      Assert.Empty(provider.FindAll(".cover-letter-text"));
      Assert.Empty(provider.FindAll(".cover-letter-copy"));
      Assert.Empty(provider.FindAll("textarea"));
    });
  }

  [Fact]
  public async Task Copy_ClickCopyButton_WritesLetterToClipboard()
  {
    Context.JSInterop.SetupVoid("navigator.clipboard.writeText", Letter);
    var (provider, _) = await ShowAsync(null, Letter, true);

    provider.WaitForElement(".cover-letter-copy");
    provider.Find("button.cover-letter-copy, .cover-letter-copy button").Click();

    provider.WaitForAssertion(() =>
    {
      var call = Context.JSInterop.VerifyInvoke("navigator.clipboard.writeText");
      Assert.Equal(Letter, Assert.Single(call.Arguments));
    });
  }

  [Fact]
  public async Task Copy_ClipboardSucceeds_ShowsCopiedSnackbar()
  {
    Context.JSInterop.SetupVoid("navigator.clipboard.writeText", Letter).SetVoidResult();
    var (provider, _) = await ShowAsync(null, Letter, true);

    provider.WaitForElement(".cover-letter-copy");
    provider.Find("button.cover-letter-copy, .cover-letter-copy button").Click();

    provider.WaitForAssertion(() =>
    {
      var snackbar = Assert.Single(Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
      Assert.Equal(Severity.Success, snackbar.Severity);
      Assert.Equal("Copied", snackbar.Message?.ToString());
    });
  }

  [Fact]
  public async Task Copy_ClipboardUnavailable_ShowsWarningSnackbar()
  {
    Context.JSInterop.SetupVoid("navigator.clipboard.writeText", Letter).SetException(new JSException("not allowed"));
    var (provider, _) = await ShowAsync(null, Letter, true);

    provider.WaitForElement(".cover-letter-copy");
    provider.Find("button.cover-letter-copy, .cover-letter-copy button").Click();

    provider.WaitForAssertion(() =>
    {
      var snackbar = Assert.Single(Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
      Assert.Equal(Severity.Warning, snackbar.Severity);
      Assert.Equal("Could not copy, select the text manually", snackbar.Message?.ToString());
    });
  }

  private Task<(IRenderedComponent<MudDialogProvider> Provider, IDialogReference Reference)> ShowAsync(
    string? draft,
    string? sentLetter,
    bool hasApplication)
  {
    return ShowDialogAsync(new DialogParameters<CoverLetterDialog>
    {
      { d => d.Draft, draft },
      { d => d.SentLetter, sentLetter },
      { d => d.HasApplication, hasApplication },
    });
  }
}
