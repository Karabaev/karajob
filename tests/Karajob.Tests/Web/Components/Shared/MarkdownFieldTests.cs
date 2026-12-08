using Bunit;
using Karajob.Web.Components.Shared;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Karajob.Tests.Web.Components.Shared;

public class MarkdownFieldTests : IAsyncLifetime
{
  private BunitContext Context { get; } = new();

  [Fact]
  public void Render_Default_HasTextareaAndPreview()
  {
    var cut = Context.Render<MarkdownField>();

    Assert.NotNull(cut.Find("textarea"));
    Assert.NotNull(cut.Find(".markdown-field-preview.markdown-body"));
  }

  [Fact]
  public void Render_ValueWithMarkdown_ShowsRenderedHtmlInPreview()
  {
    var cut = Context.Render<MarkdownField>(p => p.Add(c => c.Value, "## Hi\n\n- a"));

    var preview = cut.Find(".markdown-field-preview");
    Assert.NotNull(preview.QuerySelector("h2"));
    Assert.NotNull(preview.QuerySelector("li"));
  }

  [Fact]
  public void Render_ValueWithMarkdown_KeepsRawTextInTextarea()
  {
    var cut = Context.Render<MarkdownField>(p => p.Add(c => c.Value, "## Hi\n\n- a"));

    Assert.Equal("## Hi\n\n- a", cut.Find("textarea").TextContent.Replace("\r\n", "\n").TrimStart('\n'));
  }

  [Fact]
  public void Render_NullValue_HasEmptyPreview()
  {
    var cut = Context.Render<MarkdownField>(p => p.Add(c => c.Value, (string?)null));

    Assert.Equal("", cut.Find(".markdown-field-preview").TextContent.Trim());
  }

  [Fact]
  public void Input_TextTyped_UpdatesPreview()
  {
    var cut = Context.Render<MarkdownField>(p => p.Add(c => c.Value, ""));

    cut.Find("textarea").Input("# Title");

    cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".markdown-field-preview").QuerySelector("h1")));
  }

  [Fact]
  public void Input_TextTyped_FiresValueChangedWithRawText()
  {
    string? received = null;
    var cut = Context.Render<MarkdownField>(p => p
      .Add(c => c.Value, "")
      .Add(c => c.ValueChanged, (string? v) => received = v));

    cut.Find("textarea").Input("## Duties\n\n- one");

    cut.WaitForAssertion(() => Assert.Equal("## Duties\n\n- one", received));
  }

  [Fact]
  public void Render_ScriptInValue_IsEscapedInPreview()
  {
    var cut = Context.Render<MarkdownField>(p => p.Add(c => c.Value, "<script>alert(1)</script>"));

    var preview = cut.Find(".markdown-field-preview");
    Assert.Null(preview.QuerySelector("script"));
    Assert.Contains("&lt;script&gt;", preview.InnerHtml);
  }

  [Fact]
  public void Input_ScriptTyped_IsEscapedInPreview()
  {
    var cut = Context.Render<MarkdownField>(p => p.Add(c => c.Value, ""));

    cut.Find("textarea").Input("<script>alert(1)</script>");

    cut.WaitForAssertion(() =>
    {
      var preview = cut.Find(".markdown-field-preview");
      Assert.Null(preview.QuerySelector("script"));
      Assert.Contains("&lt;script&gt;", preview.InnerHtml);
    });
  }

  [Fact]
  public void Render_Default_HasEditorTabThenPreviewTab()
  {
    var cut = Context.Render<MarkdownField>();

    Assert.Equal(["Editor", "Preview"], cut.FindAll("[role=tab]").Select(t => t.TextContent.Trim()));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("## Hi")]
  public void Render_AnyValue_PreviewTabIsActive(string? value)
  {
    var cut = Context.Render<MarkdownField>(p => p.Add(c => c.Value, value));

    Assert.Equal("Preview", ActiveTab(cut));
    Assert.NotNull(cut.Find(".mud-tab-panel-active .markdown-field-preview"));
  }

  [Fact]
  public void Render_Default_KeepsEditorTextareaInInactivePanel()
  {
    var cut = Context.Render<MarkdownField>();

    Assert.NotNull(cut.Find("[role=tabpanel]:not(.mud-tab-panel-active) .markdown-field-editor textarea"));
  }

  [Fact]
  public void ClickEditorTab_Default_ActivatesEditorPanel()
  {
    var cut = Context.Render<MarkdownField>();

    ClickTab(cut, "Editor");

    Assert.Equal("Editor", ActiveTab(cut));
    Assert.NotNull(cut.Find(".mud-tab-panel-active .markdown-field-editor textarea"));
    Assert.NotNull(cut.Find("[role=tabpanel]:not(.mud-tab-panel-active) .markdown-field-preview"));
  }

  [Fact]
  public void ClickPreviewTab_AfterEditorTab_ActivatesPreviewPanel()
  {
    var cut = Context.Render<MarkdownField>();
    ClickTab(cut, "Editor");

    ClickTab(cut, "Preview");

    Assert.Equal("Preview", ActiveTab(cut));
    Assert.NotNull(cut.Find(".mud-tab-panel-active .markdown-field-preview"));
  }

  [Fact]
  public void Input_TextTypedOnEditorTab_StaysOnEditorTab()
  {
    var cut = Context.Render<MarkdownField>(p => p.Add(c => c.Value, ""));
    ClickTab(cut, "Editor");

    cut.Find("textarea").Input("# Title");

    cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".markdown-field-preview").QuerySelector("h1")));
    Assert.Equal("Editor", ActiveTab(cut));
  }

  [Fact]
  public void Render_Label_IsShownAboveTabs()
  {
    var cut = Context.Render<MarkdownField>(p => p.Add(c => c.Label, "Job description"));

    var label = cut.Markup.IndexOf("Job description", StringComparison.Ordinal);
    var tabs = cut.Markup.IndexOf("role=\"tablist\"", StringComparison.Ordinal);
    Assert.True(label >= 0 && label < tabs, $"Expected the label before the tab list, got label at {label} and tab list at {tabs}.");
  }

  [Fact]
  public void Render_Default_IsNotExpanded()
  {
    var cut = Context.Render<MarkdownField>();

    Assert.Equal("Expand", cut.Find(".markdown-field-expand").GetAttribute("aria-label"));
    Assert.DoesNotContain("markdown-field-expanded", cut.Find(".markdown-field").ClassList);
  }

  [Fact]
  public void ClickExpand_Collapsed_ExpandsRootAndLabelsButtonCollapse()
  {
    var cut = Context.Render<MarkdownField>();

    cut.Find(".markdown-field-expand").Click();

    Assert.Contains("markdown-field-expanded", cut.Find(".markdown-field").ClassList);
    Assert.Equal("Collapse", cut.Find(".markdown-field-expand").GetAttribute("aria-label"));
  }

  [Fact]
  public void ClickExpand_Expanded_CollapsesRootAndLabelsButtonExpand()
  {
    var cut = Context.Render<MarkdownField>();
    cut.Find(".markdown-field-expand").Click();

    cut.Find(".markdown-field-expand").Click();

    Assert.DoesNotContain("markdown-field-expanded", cut.Find(".markdown-field").ClassList);
    Assert.Equal("Expand", cut.Find(".markdown-field-expand").GetAttribute("aria-label"));
  }

  [Fact]
  public void ClickExpand_WithClass_KeepsCustomClassOnRoot()
  {
    var cut = Context.Render<MarkdownField>(p => p.Add(c => c.Class, "my-field"));

    cut.Find(".markdown-field-expand").Click();

    Assert.NotNull(cut.Find(".markdown-field.my-field.markdown-field-expanded"));
  }

  [Fact]
  public void ClickExpand_OnEditorTab_KeepsEditorTabActive()
  {
    var cut = Context.Render<MarkdownField>();
    ClickTab(cut, "Editor");

    cut.Find(".markdown-field-expand").Click();

    Assert.Equal("Editor", ActiveTab(cut));
  }

  [Fact]
  public void Render_Class_IsAppliedToRoot()
  {
    var cut = Context.Render<MarkdownField>(p => p.Add(c => c.Class, "my-field"));

    Assert.NotNull(cut.Find(".markdown-field.my-field"));
  }

  private static string ActiveTab(IRenderedComponent<MarkdownField> cut) =>
    cut.Find("[role=tab][aria-selected=true]").TextContent.Trim();

  private static void ClickTab(IRenderedComponent<MarkdownField> cut, string text) =>
    cut.FindAll("[role=tab]").Single(t => t.TextContent.Trim() == text).Click();

  public Task InitializeAsync() => Task.CompletedTask;

  // MudBlazor services are IAsyncDisposable only, and xUnit v2 disposes test classes synchronously.
  public async Task DisposeAsync()
  {
    await Context.DisposeAsync();
  }

  public MarkdownFieldTests()
  {
    Context.JSInterop.Mode = JSRuntimeMode.Loose;
    Context.Services.AddMudServices();
    Context.Services.AddLocalization();
    Context.Render<MudPopoverProvider>();
  }
}
