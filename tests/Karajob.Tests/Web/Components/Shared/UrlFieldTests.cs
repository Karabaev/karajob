using Bunit;
using Karajob.Web.Components.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Karajob.Tests.Web.Components.Shared;

public class UrlFieldTests : IAsyncLifetime
{
  private BunitContext Context { get; } = new();

  [Fact]
  public void Render_HttpsValue_ShowsOpenLinkToNormalizedUri()
  {
    var cut = Render("  https://example.com  ");

    var link = Assert.Single(cut.FindAll("a.url-field-open"));
    Assert.Equal("https://example.com/", link.GetAttribute("href"));
  }

  [Fact]
  public void Render_HttpValue_ShowsOpenLink()
  {
    var cut = Render("http://example.com/jobs/1");

    var link = Assert.Single(cut.FindAll("a.url-field-open"));
    Assert.Equal("http://example.com/jobs/1", link.GetAttribute("href"));
  }

  [Fact]
  public void Render_OpenLink_OpensInNewTabWithoutOpener()
  {
    var cut = Render("https://example.com/jobs/1");

    var link = Assert.Single(cut.FindAll("a.url-field-open"));
    Assert.Equal("_blank", link.GetAttribute("target"));
    Assert.Equal("noopener noreferrer", link.GetAttribute("rel"));
  }

  [Fact]
  public void Render_OpenLink_HasAccessibleLabel()
  {
    var cut = Render("https://example.com/jobs/1");

    var link = Assert.Single(cut.FindAll("a.url-field-open"));
    Assert.Equal("Open the link", link.GetAttribute("aria-label"));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("not a url")]
  [InlineData("javascript:alert(1)")]
  [InlineData("ftp://x.com")]
  public void Render_ValueNotOpenable_ShowsFieldWithoutOpenLink(string? value)
  {
    var cut = Render(value);

    Assert.Single(cut.FindAll(".url-field input"));
    Assert.Empty(cut.FindAll(".url-field-open"));
  }

  [Fact]
  public void Render_OpenableValue_RootContainsBothInputAndOpenLink()
  {
    var cut = Render("https://example.com/jobs/1");

    var root = Assert.Single(cut.FindAll(".url-field"));
    Assert.NotNull(root.QuerySelector("input"));
    Assert.NotNull(root.QuerySelector(".url-field-open"));
  }

  [Fact]
  public void Render_Value_IsShownInInput()
  {
    var cut = Render("https://example.com/jobs/1");

    var input = Assert.Single(cut.FindAll("input"));
    Assert.Equal("https://example.com/jobs/1", input.GetAttribute("value"));
  }

  [Fact]
  public void Render_Default_InputIsUrlTypeWithoutSpellcheck()
  {
    var cut = Render(null);

    var input = Assert.Single(cut.FindAll("input"));
    Assert.Equal("url", input.GetAttribute("type"));
    Assert.Equal("false", input.GetAttribute("spellcheck"));
  }

  [Fact]
  public void Input_TextTyped_FiresValueChangedWithTypedText()
  {
    string? received = null;
    var cut = Context.Render<UrlField>(p => p
      .Add(c => c.Value, "")
      .Add(c => c.ValueChanged, (string? v) => received = v));

    Assert.Single(cut.FindAll("input")).Input("https://example.com/jobs/2");

    cut.WaitForAssertion(() => Assert.Equal("https://example.com/jobs/2", received));
  }

  [Fact]
  public void Input_OpenableUrlTypedAndBoundByParent_ShowsOpenLinkToIt()
  {
    string? received = null;
    var cut = Context.Render<UrlField>(p => p
      .Add(c => c.Value, "")
      .Add(c => c.ValueChanged, (string? v) => received = v));

    Assert.Single(cut.FindAll("input")).Input("https://example.com/jobs/2");
    cut.Render(p => p.Add(c => c.Value, received));

    cut.WaitForAssertion(() => Assert.Equal(
      "https://example.com/jobs/2",
      Assert.Single(cut.FindAll(".url-field-open")).GetAttribute("href")));
  }

  [Fact]
  public void Input_NotOpenableTextTypedAndBoundByParent_HidesOpenLink()
  {
    string? received = null;
    var cut = Context.Render<UrlField>(p => p
      .Add(c => c.Value, "https://example.com/jobs/1")
      .Add(c => c.ValueChanged, (string? v) => received = v));
    Assert.Single(cut.FindAll(".url-field-open"));

    cut.Find("input").Input("not a url");
    cut.Render(p => p.Add(c => c.Value, received));

    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".url-field-open")));
  }

  [Fact]
  public void Render_ErrorWithText_ShowsErrorText()
  {
    var cut = Context.Render<UrlField>(p => p
      .Add(c => c.Error, true)
      .Add(c => c.ErrorText, "Enter a valid link"));

    Assert.Contains("Enter a valid link", cut.Markup);
    Assert.NotEmpty(cut.FindAll(".mud-input-error"));
  }

  [Fact]
  public void Blur_RequiredWithError_KeepsErrorText()
  {
    var cut = Context.Render<UrlField>(p => p
      .Add(c => c.Required, true)
      .Add(c => c.Value, "not a url")
      .Add(c => c.Error, true)
      .Add(c => c.ErrorText, "Enter a valid link"));

    cut.Find("input").Blur();

    Assert.Contains("Enter a valid link", cut.Find(".mud-input-error").TextContent);
  }

  [Fact]
  public void Render_Class_IsAppliedToTextField()
  {
    var cut = Context.Render<UrlField>(p => p.Add(c => c.Class, "my-class"));

    Assert.Single(cut.FindAll(".url-field .my-class input"));
  }

  [Fact]
  public void Render_Label_IsShown()
  {
    var cut = Context.Render<UrlField>(p => p.Add(c => c.Label, "Careers page"));

    Assert.Contains("Careers page", cut.Markup);
  }

  [Fact]
  public void Render_Placeholder_IsSetOnInput()
  {
    var cut = Context.Render<UrlField>(p => p.Add(c => c.Placeholder, "https://example.com"));

    var input = Assert.Single(cut.FindAll("input"));
    Assert.Equal("https://example.com", input.GetAttribute("placeholder"));
  }

  [Fact]
  public void Render_HelperText_IsShown()
  {
    var cut = Context.Render<UrlField>(p => p.Add(c => c.HelperText, "Link to the jobs page"));

    Assert.Contains("Link to the jobs page", cut.Markup);
  }

  [Fact]
  public void Render_Required_MarksTextFieldRequired()
  {
    var cut = Context.Render<UrlField>(p => p.Add(c => c.Required, true));

    var field = Assert.Single(cut.FindComponents<MudTextField<string>>());
    Assert.True(field.Instance.Required);
  }

  [Fact]
  public void KeyDown_OnInput_FiresOnKeyDown()
  {
    string? key = null;
    var cut = Context.Render<UrlField>(p => p
      .Add(c => c.OnKeyDown, (KeyboardEventArgs e) => key = e.Key));

    Assert.Single(cut.FindAll("input")).KeyDown("Enter");

    cut.WaitForAssertion(() => Assert.Equal("Enter", key));
  }

  [Fact]
  public async Task FocusAsync_Rendered_FocusesInput()
  {
    var cut = Render(null);

    await cut.InvokeAsync(() => cut.Instance.FocusAsync().AsTask());

    var inputId = cut.Find("input").GetAttribute("blazor:elementreference");
    Assert.Contains(
      Context.JSInterop.Invocations,
      i => i.Identifier == "Blazor._internal.domWrapper.focus" && ((ElementReference)i.Arguments[0]!).Id == inputId);
  }

  private IRenderedComponent<UrlField> Render(string? value) =>
    Context.Render<UrlField>(p => p.Add(c => c.Value, value));

  public Task InitializeAsync() => Task.CompletedTask;

  // MudBlazor services are IAsyncDisposable only, and xUnit v2 disposes test classes synchronously.
  public async Task DisposeAsync()
  {
    await Context.DisposeAsync();
  }

  public UrlFieldTests()
  {
    Context.JSInterop.Mode = JSRuntimeMode.Loose;
    Context.Services.AddMudServices();
    Context.Services.AddLocalization();
    Context.Render<MudPopoverProvider>();
  }
}
