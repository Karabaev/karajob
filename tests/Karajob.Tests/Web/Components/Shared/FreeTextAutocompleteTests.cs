using Microsoft.Extensions.DependencyInjection;
using Bunit;
using Karajob.Web.Components.Shared;
using MudBlazor;
using MudBlazor.Services;

namespace Karajob.Tests.Web.Components.Shared;

public class FreeTextAutocompleteTests : IAsyncLifetime
{
  private const string EmptyText = "Nothing";

  private readonly BunitContext context = new();
  private IRenderedComponent<MudPopoverProvider> popovers = null!;
  private string? value;

  [Theory]
  [InlineData("Tools")]
  [InlineData("Custom")]
  public void Enter_OnFocusedFilledField_KeepsValue(string initial)
  {
    var cut = Render(initial);

    Open(cut);
    Press(cut, "Enter");

    Assert.Equal(initial, value);
  }

  [Fact]
  public void Enter_OnFocusedEmptyField_StaysEmpty()
  {
    var cut = Render(null);

    Open(cut);
    Press(cut, "Enter");

    Assert.True(string.IsNullOrEmpty(value));
  }

  [Fact]
  public void Enter_AfterDeletingText_ClearsValue()
  {
    var cut = Render("Tools");
    Open(cut);

    Type(cut, "", EmptyText);
    Press(cut, "Enter");

    Assert.True(string.IsNullOrEmpty(value), $"The value is '{value}'.");
  }

  [Theory]
  [InlineData("Game")]
  [InlineData("Brand new")]
  public void Enter_OnTextWithoutExactMatch_KeepsTypedText(string text)
  {
    var cut = Render(null);
    Open(cut);

    Type(cut, text, text);
    Press(cut, "Enter");

    Assert.Equal(text, value);
  }

  [Fact]
  public void Enter_OnTextDifferingInCase_StaysOnThatItem()
  {
    var cut = Render(null);
    Open(cut);

    Type(cut, "tools", "Tools");
    Press(cut, "Enter");

    Assert.Equal("Tools", value, ignoreCase: true);
  }

  [Fact]
  public void Blur_AfterTyping_KeepsTypedText()
  {
    var cut = Render(null);
    Open(cut);

    Type(cut, "Brand new", null);
    Press(cut, "Tab");
    cut.Find("input").Blur();

    cut.WaitForAssertion(() => Assert.Equal("Brand new", value));
  }

  [Fact]
  public void Type_PartOfItem_StillSuggestsIt()
  {
    var cut = Render(null);
    Open(cut);

    Type(cut, "Game", "Gameplay");

    Assert.DoesNotContain("Backend", Options());
  }

  private IRenderedComponent<FreeTextAutocomplete> Render(string? initial)
  {
    value = initial;
    popovers = context.Render<MudPopoverProvider>();
    return context.Render<FreeTextAutocomplete>(p => p
      .Add(c => c.Items, ["Backend", "Gameplay", "Tools"])
      .Add(c => c.Label, "Group")
      .Add(c => c.EmptyText, EmptyText)
      .Bind(c => c.Value, initial, v => value = v));
  }

  private void Open(IRenderedComponent<FreeTextAutocomplete> cut)
  {
    cut.Find("input").Focus();
    popovers.WaitForAssertion(() => Assert.NotEmpty(Options()));
  }

  private void Type(IRenderedComponent<FreeTextAutocomplete> cut, string text, string? expectedOption)
  {
    cut.Find("input").Input(text);
    if (expectedOption is null) return;

    popovers.WaitForAssertion(() =>
    {
      Assert.Contains(expectedOption, Options());
      Assert.True(text.Length == 0 || !Options().Contains("Backend"));
    });
  }

  private static void Press(IRenderedComponent<FreeTextAutocomplete> cut, string key)
  {
    cut.Find("input").KeyDown(key);
  }

  private List<string> Options()
  {
    return popovers.FindAll(".mud-list-item").Select(e => e.TextContent.Trim()).ToList();
  }

  public Task InitializeAsync()
  {
    return Task.CompletedTask;
  }

  public async Task DisposeAsync()
  {
    await context.DisposeAsync();
  }

  public FreeTextAutocompleteTests()
  {
    context.JSInterop.Mode = JSRuntimeMode.Loose;
    context.Services.AddMudServices();
    context.Services.AddLocalization();
  }
}
