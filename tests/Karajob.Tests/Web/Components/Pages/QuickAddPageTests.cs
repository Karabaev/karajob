using System.Text.Json;
using Bunit;
using Karajob.Application.Vacancies;
using Karajob.Domain.Vacancies;
using Karajob.Tests.Web.Components.Shared;
using Karajob.Tests.Web.Components.Vacancies;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor;
using QuickAddPage = Karajob.Web.Components.Pages.QuickAdd;

namespace Karajob.Tests.Web.Components.Pages;

public class QuickAddPageTests : VacancyWebFixture
{
  private const string ModulePath = "./Components/Pages/QuickAdd.razor.js";
  private const string PageUrl = "https://jobs.example.org/openings/12";
  private const string PageOrigin = "https://jobs.example.org";
  private const string Description = ".quick-add-description textarea";

  [Fact]
  public void Render_UrlQuery_PrefillsUrlField()
  {
    var cut = RenderAt("?url=" + Uri.EscapeDataString("https://example.com/jobs/7"));

    var input = cut.WaitForElement(".quick-add-url input");

    Assert.Equal("https://example.com/jobs/7", input.GetAttribute("value"));
  }

  [Fact]
  public void Render_TextQueryWithLink_ExtractsUrlAndPutsLeftoverInNote()
  {
    var cut = RenderAt("?text=" + Uri.EscapeDataString("Senior Dev at Studio https://example.com/jobs/7"));

    var url = cut.WaitForElement(".quick-add-url input");

    Assert.Equal("https://example.com/jobs/7", url.GetAttribute("value"));
    Assert.Contains("Senior Dev at Studio", cut.Find(".quick-add-note textarea").TextContent);
  }

  [Fact]
  public void Render_TitleQuery_PrefillsTitleField()
  {
    var cut = RenderAt("?url=" + Uri.EscapeDataString("https://example.com/jobs/7") + "&title=Unity%20Dev");

    var title = cut.WaitForElement(".quick-add-title input");

    Assert.Equal("Unity Dev", title.GetAttribute("value"));
  }

  [Fact]
  public void Render_NoQuery_ShowsEmptyForm()
  {
    var cut = RenderAt(string.Empty);

    var url = cut.WaitForElement(".quick-add-url input");

    Assert.True(string.IsNullOrEmpty(url.GetAttribute("value")));
  }

  [Fact]
  public async Task Submit_PrefilledUrl_CreatesInboxVacancyAndNavigatesToInbox()
  {
    var cut = RenderAt("?url=" + Uri.EscapeDataString("https://example.com/jobs/7") + "&text=from%20a%20friend");
    cut.WaitForElement(".quick-add-submit");

    await cut.InvokeAsync(() => cut.Find(".quick-add-submit").Click());

    var item = Assert.Single(await Vacancies.ListAsync(VacancyStage.Inbox));
    Assert.Equal("https://example.com/jobs/7", item.Url);
    var found = await Vacancies.FindAsync(item.Id);
    Assert.Equal("from a friend", found!.Notes);
    var navigation = Context.Services.GetRequiredService<NavigationManager>();
    cut.WaitForAssertion(() => Assert.EndsWith("/inbox", navigation.Uri, StringComparison.OrdinalIgnoreCase));
  }

  [Fact]
  public async Task Submit_InvalidUrl_ShowsErrorDoesNotNavigateAndCreatesNothing()
  {
    var cut = RenderAt("?text=" + Uri.EscapeDataString("just words, no link"));
    cut.WaitForElement(".quick-add-submit");
    var navigation = Context.Services.GetRequiredService<NavigationManager>();
    var before = navigation.Uri;

    await cut.InvokeAsync(() => cut.Find(".quick-add-submit").Click());

    cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".quick-add-url .mud-input-error")));
    Assert.Equal(before, navigation.Uri);
    Assert.Empty(await Vacancies.ListAsync(VacancyStage.Inbox));
  }

  [Fact]
  public void Render_UrlQuery_ShowsUrlFieldOpenLink()
  {
    var cut = RenderAt("?url=" + Uri.EscapeDataString("https://example.com/jobs/7"));

    UrlFieldProbe.AssertOpens(cut, ".quick-add-url", "https://example.com/jobs/7");
  }

  [Fact]
  public async Task Render_SharedLinkWithTitleOfExistingVacancy_ShowsExistingVacancy()
  {
    await Vacancies.CreateAsync(Input("https://example.com/jobs/7", title: "Stored title"));

    var cut = RenderAt("?url=" + Uri.EscapeDataString("https://example.com/jobs/7") + "&title=Shared%20title");

    var panel = cut.WaitForElement(".quick-add-existing", TimeSpan.FromSeconds(3));
    Assert.Contains("Stored title", panel.TextContent);
    Assert.Empty(cut.FindAll(".quick-add-title"));
    Assert.Empty(cut.FindAll(".quick-add-submit"));
  }

  [Fact]
  public async Task ReturnToInbox_SharedLinkOfDismissedVacancy_ReturnsItAndNavigatesToInbox()
  {
    var vacancy = await Vacancies.CreateAsync(Input("https://example.com/jobs/7", title: "Stored title"));
    await Vacancies.DismissAsync(vacancy.Id, new DismissInput(DismissReason.WrongStack, null));
    var cut = RenderAt("?url=" + Uri.EscapeDataString("https://example.com/jobs/7") + "&title=Shared%20title");
    cut.WaitForElement(".quick-add-return", TimeSpan.FromSeconds(3));

    await cut.InvokeAsync(() => cut.Find(".quick-add-return").Click());

    var navigation = Context.Services.GetRequiredService<NavigationManager>();
    cut.WaitForAssertion(
      () => Assert.EndsWith("/inbox", navigation.Uri, StringComparison.OrdinalIgnoreCase),
      TimeSpan.FromSeconds(3));
    Assert.Equal(vacancy.Id, Assert.Single(await Vacancies.ListAsync(VacancyStage.Inbox)).Id);
  }

  [Fact]
  public async Task Open_SharedLinkOfExistingVacancy_NavigatesStraightToCard()
  {
    var vacancy = await Vacancies.CreateAsync(Input("https://example.com/jobs/7"));
    var cut = RenderAt("?url=" + Uri.EscapeDataString("https://example.com/jobs/7"));
    cut.WaitForElement(".quick-add-open", TimeSpan.FromSeconds(3));
    var navigation = Context.Services.GetRequiredService<NavigationManager>();
    var visited = new List<string>();
    navigation.LocationChanged += (_, args) => visited.Add(new Uri(args.Location).AbsolutePath);

    await cut.InvokeAsync(() => cut.Find(".quick-add-open").Click());

    cut.WaitForAssertion(() => Assert.Equal([$"/vacancies/{vacancy.Id}"], visited));
  }

  [Fact]
  public void Render_FromBookmarklet_ImportsModuleAndListensWithReferenceToPage()
  {
    var module = Context.JSInterop.SetupModule(ModulePath);
    module.Mode = JSRuntimeMode.Loose;

    var cut = RenderAt("?from=bookmarklet");

    cut.WaitForAssertion(() =>
    {
      var call = Assert.Single(module.Invocations, i => i.Identifier == "listen");
      var reference = Assert.Single(call.Arguments.OfType<DotNetObjectReference<QuickAddPage>>());
      Assert.Same(cut.Instance, reference.Value);
    });
  }

  [Fact]
  public async Task Render_WithoutFrom_DoesNotImportModule()
  {
    var cut = RenderAt("?url=" + Uri.EscapeDataString(PageUrl));
    cut.WaitForElement(".quick-add-url input");

    await Task.Delay(300);

    Assert.DoesNotContain(Context.JSInterop.Invocations, i => i.Identifier == "import" && Equals(i.Arguments[0], ModulePath));
  }

  [Fact]
  public void Render_FromBookmarkletBeforeMessage_HidesDescriptionField()
  {
    var cut = RenderAt("?from=bookmarklet&url=" + Uri.EscapeDataString(PageUrl));
    cut.WaitForElement(".quick-add-url input");

    Assert.Empty(cut.FindAll(".quick-add-description"));
  }

  [Fact]
  public async Task OnPageReceived_ValidMessage_ReplacesUrlAndTitle()
  {
    var cut = RenderAt("?from=bookmarklet&url=" + Uri.EscapeDataString("https://example.com/jobs/7") + "&title=Old%20title");
    cut.WaitForElement(".quick-add-url input");

    await ReceiveAsync(cut, PageMessage(PageUrl, "New title", "We make games."), PageOrigin);

    cut.WaitForAssertion(() =>
    {
      Assert.Equal(PageUrl, cut.Find(".quick-add-url input").GetAttribute("value"));
      Assert.Equal("New title", cut.Find(".quick-add-title input").GetAttribute("value"));
    });
  }

  [Fact]
  public async Task OnPageReceived_ValidMessage_ShowsProcessedTextInDescriptionField()
  {
    var cut = RenderAt("?from=bookmarklet");
    cut.WaitForElement(".quick-add-url input");

    await ReceiveAsync(cut, PageMessage(PageUrl, "Unity Dev", "  About us  \n\n\n  We make games.  "), PageOrigin);

    cut.WaitForAssertion(() => Assert.Equal("About us\n\nWe make games.", cut.Find(Description).TextContent.Trim()));
  }

  [Fact]
  public async Task OnPageReceived_OriginMismatch_ChangesNothing()
  {
    var cut = RenderAt("?from=bookmarklet&url=" + Uri.EscapeDataString("https://example.com/jobs/7") + "&title=Old%20title");
    cut.WaitForElement(".quick-add-url input");

    await ReceiveAsync(cut, PageMessage(PageUrl, "New title", "We make games."), "https://evil.example");

    Assert.Equal("https://example.com/jobs/7", cut.Find(".quick-add-url input").GetAttribute("value"));
    Assert.Equal("Old title", cut.Find(".quick-add-title input").GetAttribute("value"));
    Assert.Empty(cut.FindAll(".quick-add-description"));
  }

  [Fact]
  public async Task Submit_AfterPageReceived_CreatesVacancyWithPageUrlTitleAndDescription()
  {
    var cut = RenderAt("?from=bookmarklet");
    cut.WaitForElement(".quick-add-url input");
    await ReceiveAsync(cut, PageMessage(PageUrl, "Unity Dev", "We make games."), PageOrigin);
    cut.WaitForElement(Description);

    await cut.InvokeAsync(() => cut.Find(".quick-add-submit").Click());

    var navigation = Context.Services.GetRequiredService<NavigationManager>();
    cut.WaitForAssertion(
      () => Assert.EndsWith("/inbox", navigation.Uri, StringComparison.OrdinalIgnoreCase),
      TimeSpan.FromSeconds(3));
    var item = Assert.Single(await Vacancies.ListAsync(VacancyStage.Inbox));
    Assert.Equal(PageUrl, item.Url);
    Assert.Equal("Unity Dev", item.Title);
    Assert.Equal("We make games.", (await Vacancies.FindAsync(item.Id))!.Description);
  }

  [Fact]
  public async Task OnPageReceived_UrlOfExistingVacancyWithoutDescription_OffersToSaveIt()
  {
    await Vacancies.CreateAsync(Input(PageUrl, title: "Stored title"));
    var cut = RenderAt("?from=bookmarklet");
    cut.WaitForElement(".quick-add-url input");

    await ReceiveAsync(cut, PageMessage(PageUrl, "Unity Dev", "We make games."), PageOrigin);

    cut.WaitForElement(".quick-add-existing", TimeSpan.FromSeconds(3));
    Assert.Single(cut.FindAll(Description));
    Assert.Single(cut.FindAll(".quick-add-save-description"));
  }

  private static JsonElement PageMessage(string url, string? title, string? text)
  {
    return JsonSerializer.SerializeToElement(new { type = "karajob:page", url, title, text });
  }

  private static Task ReceiveAsync(IRenderedComponent<QuickAddPage> cut, JsonElement data, string origin)
  {
    return cut.InvokeAsync(() => cut.Instance.OnPageReceived(data, origin));
  }

  private IRenderedComponent<QuickAddPage> RenderAt(string query)
  {
    Context.Render<MudPopoverProvider>();
    var navigation = Context.Services.GetRequiredService<NavigationManager>();
    navigation.NavigateTo("/quick-add" + query);
    return Context.Render<QuickAddPage>();
  }
}
