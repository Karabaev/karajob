using AngleSharp.Dom;
using Bunit;
using Karajob.Tests.Web.Components.Profiles;
using Karajob.Web.Components.Pages;
using Karajob.Web.Components.Profiles;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Pages;

public class ProfileSettingsBookmarkletTests : ProfileWebFixture
{
  [Fact]
  public void BookmarkletTab_Opened_ShowsBookmarkletPanel()
  {
    Context.Render<MudPopoverProvider>();
    var cut = Context.Render<ProfileSettings>();
    cut.WaitForAssertion(() => Assert.Contains(cut.FindAll(".mud-tab"), IsBookmarkletTab));

    cut.FindAll(".mud-tab").First(IsBookmarkletTab).Click();

    cut.WaitForAssertion(() =>
    {
      Assert.Single(cut.FindComponents<BookmarkletPanel>());
      Assert.Single(cut.FindAll(".bookmarklet-link"));
      Assert.Single(cut.FindAll(".bookmarklet-copy"));
    });
  }

  private static bool IsBookmarkletTab(IElement tab)
  {
    return tab.TextContent.Trim() == "Bookmarklet";
  }
}
