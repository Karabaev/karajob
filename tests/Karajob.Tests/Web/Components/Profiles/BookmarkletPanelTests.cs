using Bunit;
using Karajob.Web.Components.Profiles;
using Karajob.Web.Vacancies;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Profiles;

public class BookmarkletPanelTests : ProfileWebFixture
{
  private const string WriteText = "navigator.clipboard.writeText";

  [Fact]
  public void Render_ShowsBookmarkletLinkForCurrentAddress()
  {
    var cut = RenderPanel();

    var link = cut.Find(".bookmarklet-link");

    Assert.Equal(ExpectedBookmarklet(), link.GetAttribute("href"));
  }

  [Fact]
  public void Copy_Clicked_WritesBookmarkletToClipboard()
  {
    var cut = RenderPanel();

    cut.Find(".bookmarklet-copy").Click();

    cut.WaitForAssertion(() =>
    {
      var call = Context.JSInterop.VerifyInvoke(WriteText);
      Assert.Equal(ExpectedBookmarklet(), call.Arguments[0]);
    });
  }

  [Fact]
  public void Copy_ClipboardUnavailable_ShowsWarning()
  {
    Context.JSInterop.SetupVoid(WriteText, _ => true).SetException(new JSException("not allowed"));
    var cut = RenderPanel();

    cut.Find(".bookmarklet-copy").Click();

    cut.WaitForAssertion(() =>
    {
      var snackbar = Assert.Single(Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
      Assert.Equal(Severity.Warning, snackbar.Severity);
    });
  }

  private string ExpectedBookmarklet()
  {
    return Bookmarklet.Build(Context.Services.GetRequiredService<NavigationManager>().BaseUri);
  }

  private IRenderedComponent<BookmarkletPanel> RenderPanel()
  {
    Context.Render<MudPopoverProvider>();
    return Context.Render<BookmarkletPanel>();
  }
}
