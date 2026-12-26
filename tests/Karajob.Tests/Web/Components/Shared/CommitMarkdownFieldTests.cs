using Bunit;
using Karajob.Web.Components.Shared;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Karajob.Tests.Web.Components.Shared;

public class CommitMarkdownFieldTests : IAsyncLifetime
{
  private BunitContext Context { get; } = new();

  [Fact]
  public void Render_ValueWithMarkdown_ShowsRenderedHtmlInPreview()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.Value, "## Hi\n\n- a"));

    var preview = cut.Find(".markdown-field-preview");
    Assert.NotNull(preview.QuerySelector("h2"));
    Assert.NotNull(preview.QuerySelector("li"));
  }

  [Fact]
  public void Render_ScriptInValue_IsEscapedInPreview()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.Value, "<script>alert(1)</script>"));

    var preview = cut.Find(".markdown-field-preview");
    Assert.Null(preview.QuerySelector("script"));
    Assert.Contains("&lt;script&gt;", preview.InnerHtml);
  }

  [Fact]
  public void Render_ValueWithMarkdown_KeepsRawTextInEditor()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.Value, "## Hi\n\n- a"));

    Assert.Equal("## Hi\n\n- a", cut.Find("textarea").TextContent.Replace("\r\n", "\n").TrimStart('\n'));
  }

  [Fact]
  public void Render_ClassAndLabel_RootHasMarkdownFieldAndCustomClassAndLabelIsShown()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p
      .Add(c => c.Class, "vacancy-description")
      .Add(c => c.Label, "Description"));

    Assert.NotNull(cut.Find(".markdown-field.vacancy-description"));
    Assert.Contains("Description", cut.Find(".markdown-field").TextContent);
  }

  [Fact]
  public void Render_HelperText_ShowsIt()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.HelperText, "Say why"));

    Assert.Equal("Say why", cut.Find(".commit-field-helper").TextContent.Trim());
  }

  [Theory]
  [InlineData(null)]
  [InlineData("  ")]
  public void Render_NoHelperText_HasNoHelperElement(string? helperText)
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.HelperText, helperText));

    Assert.Empty(cut.FindAll(".commit-field-helper"));
  }

  [Fact]
  public void Render_Default_HasNoToolbar()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.Value, "text"));

    Assert.Empty(cut.FindAll(".commit-field-toolbar"));
  }

  [Fact]
  public void Render_NullValue_HasNoToolbar()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.Value, (string?)null));

    Assert.Empty(cut.FindAll(".commit-field-toolbar"));
  }

  [Fact]
  public void ClickExpand_Collapsed_ExpandsRootAndLabelsButtonCollapse()
  {
    var cut = Context.Render<CommitMarkdownField>();

    cut.Find(".markdown-field-expand").Click();

    Assert.Contains("markdown-field-expanded", cut.Find(".markdown-field").ClassList);
    Assert.Equal("Collapse", cut.Find(".markdown-field-expand").GetAttribute("aria-label"));
  }

  [Fact]
  public void Render_Default_ExpandButtonLabelsExpand()
  {
    var cut = Context.Render<CommitMarkdownField>();

    Assert.Equal("Expand", cut.Find(".markdown-field-expand").GetAttribute("aria-label"));
    Assert.DoesNotContain("markdown-field-expanded", cut.Find(".markdown-field").ClassList);
  }

  [Fact]
  public void Input_TextDifferentFromValue_ShowsToolbarWithSaveCancelAndModeToggle()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.Value, "old"));

    cut.Find("textarea").Input("new");

    cut.WaitForAssertion(() =>
    {
      var toolbar = cut.Find(".commit-field-toolbar");
      Assert.NotNull(toolbar.QuerySelector(".commit-field-save"));
      Assert.NotNull(toolbar.QuerySelector(".commit-field-cancel"));
      Assert.Null(toolbar.QuerySelector(".commit-field-mode"));
      Assert.NotNull(cut.Find(".markdown-field-body .commit-field-mode"));
    });
  }

  [Fact]
  public void Input_TextOnEmptyValue_ShowsToolbar()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.Value, (string?)null));

    cut.Find("textarea").Input("new");

    cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".commit-field-toolbar")));
  }

  [Fact]
  public void Input_TextEqualToValueAgain_HidesToolbar()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.Value, "old"));
    cut.Find("textarea").Input("new");
    cut.WaitForElement(".commit-field-toolbar");

    cut.Find("textarea").Input("old");

    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".commit-field-toolbar")));
  }

  [Fact]
  public void Input_Text_DoesNotInvokeOnSave()
  {
    var saved = new List<string?>();
    var cut = RenderWithRecorders("old", saved, []);

    cut.Find("textarea").Input("new");

    cut.WaitForElement(".commit-field-toolbar");
    Assert.Empty(saved);
  }

  [Fact]
  public void ClickSave_DraftEdited_InvokesOnSaveOnceWithDraft()
  {
    var saved = new List<string?>();
    var cut = RenderWithRecorders("old", saved, []);
    cut.Find("textarea").Input("## new\n\n- item");
    cut.WaitForElement(".commit-field-toolbar");

    cut.Find(".commit-field-save").Click();

    cut.WaitForAssertion(() => Assert.Equal(["## new\n\n- item"], saved));
  }

  [Fact]
  public void ClickSave_ParentKeepsOldValue_HidesToolbar()
  {
    var cut = RenderWithRecorders("old", [], []);
    cut.Find("textarea").Input("new");
    cut.WaitForElement(".commit-field-toolbar");

    cut.Find(".commit-field-save").Click();

    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".commit-field-toolbar")));
  }

  [Fact]
  public void ClickSave_ParentAppliesSavedValue_HidesToolbarAndKeepsPreview()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.Value, "old"));
    cut.Find("textarea").Input("# new");
    cut.WaitForElement(".commit-field-toolbar");

    cut.Find(".commit-field-save").Click();
    cut.Render(p => p.Add(c => c.Value, "# new"));

    cut.WaitForAssertion(() =>
    {
      Assert.Empty(cut.FindAll(".commit-field-toolbar"));
      Assert.NotNull(cut.Find(".markdown-field-preview").QuerySelector("h1"));
    });
  }

  [Fact]
  public void ClickCancel_DraftEdited_RestoresValueInvokesOnCancelAndHidesToolbar()
  {
    var saved = new List<string?>();
    var cancels = new List<int>();
    var cut = RenderWithRecorders("old", saved, cancels);
    cut.Find("textarea").Input("new");
    cut.WaitForElement(".commit-field-toolbar");

    cut.Find(".commit-field-cancel").Click();

    cut.WaitForAssertion(() =>
    {
      Assert.Empty(cut.FindAll(".commit-field-toolbar"));
      Assert.Equal("old", cut.Find("textarea").TextContent.Replace("\r\n", "\n").Trim('\n'));
      Assert.Equal(1, cancels.Count);
    });
    Assert.Empty(saved);
  }

  [Fact]
  public void ClickCancel_DraftEdited_PreviewShowsOriginalValue()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.Value, "# old"));
    cut.Find("textarea").Input("## changed");
    cut.WaitForElement(".commit-field-toolbar");

    cut.Find(".commit-field-cancel").Click();

    cut.WaitForAssertion(() =>
    {
      var preview = cut.Find(".markdown-field-preview");
      Assert.NotNull(preview.QuerySelector("h1"));
      Assert.Null(preview.QuerySelector("h2"));
    });
  }

  [Fact]
  public void ClickModeToggle_WithToolbarShown_KeepsToolbarAndDoesNotSave()
  {
    var saved = new List<string?>();
    var cut = RenderWithRecorders("old", saved, []);
    cut.Find("textarea").Input("new");
    cut.WaitForElement(".commit-field-toolbar");

    cut.Find(".commit-field-mode").Click();

    Assert.NotNull(cut.Find(".commit-field-toolbar"));
    Assert.Empty(saved);
  }

  [Fact]
  public void Render_ValueReplacedByParentWithoutPendingEdit_ShowsNewValue()
  {
    var cut = Context.Render<CommitMarkdownField>(p => p.Add(c => c.Value, "first"));

    cut.Render(p => p.Add(c => c.Value, "# second"));

    cut.WaitForAssertion(() =>
    {
      Assert.NotNull(cut.Find(".markdown-field-preview").QuerySelector("h1"));
      Assert.Empty(cut.FindAll(".commit-field-toolbar"));
    });
  }

  [Fact]
  public void KeyDown_CtrlEnterOnEditor_SavesDraft()
  {
    var saved = new List<string?>();
    var cut = RenderWithRecorders("old", saved, []);
    cut.Find("textarea").Input("new");
    cut.WaitForElement(".commit-field-toolbar");

    cut.Find("textarea").KeyDown(Key.Control + Key.Enter);

    cut.WaitForAssertion(() => Assert.Equal(["new"], saved));
  }

  [Fact]
  public void KeyDown_EscapeOnEditor_CancelsEdit()
  {
    var saved = new List<string?>();
    var cancels = new List<int>();
    var cut = RenderWithRecorders("old", saved, cancels);
    cut.Find("textarea").Input("new");
    cut.WaitForElement(".commit-field-toolbar");

    cut.Find("textarea").KeyDown(Key.Escape);

    cut.WaitForAssertion(() =>
    {
      Assert.Empty(cut.FindAll(".commit-field-toolbar"));
      Assert.Equal(1, cancels.Count);
    });
    Assert.Empty(saved);
  }

  private IRenderedComponent<CommitMarkdownField> RenderWithRecorders(string value, List<string?> saved, List<int> cancels)
  {
    return Context.Render<CommitMarkdownField>(p => p
      .Add(c => c.Value, value)
      .Add(c => c.OnSave, (string? v) => saved.Add(v))
      .Add(c => c.OnCancel, () => cancels.Add(1)));
  }

  public Task InitializeAsync() => Task.CompletedTask;

  // MudBlazor services are IAsyncDisposable only, and xUnit v2 disposes test classes synchronously.
  public async Task DisposeAsync()
  {
    await Context.DisposeAsync();
  }

  public CommitMarkdownFieldTests()
  {
    Context.JSInterop.Mode = JSRuntimeMode.Loose;
    Context.Services.AddMudServices();
    Context.Services.AddLocalization();
    Context.Render<MudPopoverProvider>();
  }
}
