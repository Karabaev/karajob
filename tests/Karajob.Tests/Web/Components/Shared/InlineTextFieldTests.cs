using Bunit;
using Karajob.Web.Components.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Karajob.Tests.Web.Components.Shared;

public class InlineTextFieldTests : IAsyncLifetime
{
  private BunitContext Context { get; } = new();

  [Fact]
  public void Render_Value_ShowsTextInDisplayElement()
  {
    var cut = Context.Render<InlineTextField>(p => p.Add(c => c.Value, "Senior Unity Dev"));

    Assert.Equal("Senior Unity Dev", cut.Find(".inline-text-display").TextContent.Trim());
  }

  [Fact]
  public void Render_Value_HasNoInput()
  {
    var cut = Context.Render<InlineTextField>(p => p.Add(c => c.Value, "Senior Unity Dev"));

    Assert.Empty(cut.FindAll(".inline-text-input"));
    Assert.Empty(cut.FindAll("input"));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  public void Render_EmptyValue_ShowsPlaceholderInDisplayElement(string? value)
  {
    var cut = Context.Render<InlineTextField>(p => p
      .Add(c => c.Value, value)
      .Add(c => c.Placeholder, "Untitled vacancy"));

    Assert.Equal("Untitled vacancy", cut.Find(".inline-text-display").TextContent.Trim());
  }

  [Fact]
  public void Render_Class_IsAppliedToRoot()
  {
    var cut = Context.Render<InlineTextField>(p => p
      .Add(c => c.Value, "x")
      .Add(c => c.Class, "my-title"));

    Assert.NotNull(cut.Find(".my-title .inline-text-display"));
  }

  [Fact]
  public void Click_Display_ShowsInputWithCurrentValueAndHidesDisplay()
  {
    var cut = Context.Render<InlineTextField>(p => p.Add(c => c.Value, "Senior Unity Dev"));

    cut.Find(".inline-text-display").Click();

    Assert.Equal("Senior Unity Dev", cut.Find(".inline-text-input input").GetAttribute("value"));
    Assert.Empty(cut.FindAll(".inline-text-display"));
  }

  [Fact]
  public void Click_DisplayWithMaxLength_LimitsInputLength()
  {
    var cut = Context.Render<InlineTextField>(p => p
      .Add(c => c.Value, "x")
      .Add(c => c.MaxLength, 200));

    cut.Find(".inline-text-display").Click();

    Assert.Equal("200", cut.Find(".inline-text-input input").GetAttribute("maxlength"));
  }

  [Fact]
  public void Render_Actions_AreHiddenInDisplayMode()
  {
    var cut = Context.Render<InlineTextField>(p => p
      .Add(c => c.Value, "x")
      .Add(c => c.Actions, (RenderFragment)(b => b.AddMarkupContent(0, "<button class=\"probe-action\">go</button>"))));

    Assert.Empty(cut.FindAll(".probe-action"));
  }

  [Fact]
  public void Click_Display_ShowsActionsNextToInput()
  {
    var cut = Context.Render<InlineTextField>(p => p
      .Add(c => c.Value, "x")
      .Add(c => c.Actions, (RenderFragment)(b => b.AddMarkupContent(0, "<button class=\"probe-action\">go</button>"))));

    cut.Find(".inline-text-display").Click();

    Assert.NotNull(cut.Find(".probe-action"));
    Assert.NotNull(cut.Find(".inline-text-input"));
  }

  [Fact]
  public void Enter_ValueChanged_InvokesValueChangedOnceAndReturnsToDisplay()
  {
    var received = new List<string?>();
    var cut = RenderWithRecorder("Old", received);
    cut.Find(".inline-text-display").Click();
    cut.Find(".inline-text-input input").Input("New");

    cut.Find(".inline-text-input input").KeyDown(Key.Enter);

    cut.WaitForAssertion(() =>
    {
      Assert.Equal(["New"], received);
      Assert.Equal("New", cut.Find(".inline-text-display").TextContent.Trim());
      Assert.Empty(cut.FindAll(".inline-text-input"));
    });
  }

  [Fact]
  public void Enter_ValueUnchanged_DoesNotInvokeValueChangedButReturnsToDisplay()
  {
    var received = new List<string?>();
    var cut = RenderWithRecorder("Same", received);
    cut.Find(".inline-text-display").Click();

    cut.Find(".inline-text-input input").KeyDown(Key.Enter);

    cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".inline-text-display")));
    Assert.Empty(received);
  }

  [Fact]
  public void Blur_ValueChanged_InvokesValueChangedOnceAndReturnsToDisplay()
  {
    var received = new List<string?>();
    var cut = RenderWithRecorder("Old", received);
    cut.Find(".inline-text-display").Click();
    cut.Find(".inline-text-input input").Input("New");

    cut.Find(".inline-text-input input").Blur();

    cut.WaitForAssertion(() =>
    {
      Assert.Equal(["New"], received);
      Assert.Empty(cut.FindAll(".inline-text-input"));
    });
  }

  [Fact]
  public void Blur_ValueUnchanged_DoesNotInvokeValueChanged()
  {
    var received = new List<string?>();
    var cut = RenderWithRecorder("Same", received);
    cut.Find(".inline-text-display").Click();

    cut.Find(".inline-text-input input").Blur();

    cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".inline-text-display")));
    Assert.Empty(received);
  }

  [Fact]
  public void Escape_AfterTyping_CancelsWithoutInvokingAndKeepsOldValue()
  {
    var received = new List<string?>();
    var cut = RenderWithRecorder("Old", received);
    cut.Find(".inline-text-display").Click();
    cut.Find(".inline-text-input input").Input("New");

    cut.Find(".inline-text-input input").KeyDown(Key.Escape);

    cut.WaitForAssertion(() =>
    {
      Assert.Equal("Old", cut.Find(".inline-text-display").TextContent.Trim());
      Assert.Empty(cut.FindAll(".inline-text-input"));
    });
    Assert.Empty(received);
  }

  [Fact]
  public void Escape_ThenEditAgain_StartsFromStoredValue()
  {
    var received = new List<string?>();
    var cut = RenderWithRecorder("Old", received);
    cut.Find(".inline-text-display").Click();
    cut.Find(".inline-text-input input").Input("Discarded");
    cut.Find(".inline-text-input input").KeyDown(Key.Escape);

    cut.WaitForElement(".inline-text-display").Click();

    Assert.Equal("Old", cut.Find(".inline-text-input input").GetAttribute("value"));
  }

  private IRenderedComponent<InlineTextField> RenderWithRecorder(string value, List<string?> received)
  {
    return Context.Render<InlineTextField>(p => p
      .Add(c => c.Value, value)
      .Add(c => c.ValueChanged, (string? v) => received.Add(v)));
  }

  public Task InitializeAsync() => Task.CompletedTask;

  // MudBlazor services are IAsyncDisposable only, and xUnit v2 disposes test classes synchronously.
  public async Task DisposeAsync()
  {
    await Context.DisposeAsync();
  }

  public InlineTextFieldTests()
  {
    Context.JSInterop.Mode = JSRuntimeMode.Loose;
    Context.Services.AddMudServices();
    Context.Services.AddLocalization();
    Context.Render<MudPopoverProvider>();
  }
}
