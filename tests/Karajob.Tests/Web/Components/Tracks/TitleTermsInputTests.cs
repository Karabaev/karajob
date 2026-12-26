using Bunit;
using Karajob.Web.Components.Tracks;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace Karajob.Tests.Web.Components.Tracks;

public class TitleTermsInputTests : IAsyncLifetime
{
  private readonly List<string> _values = ["Unity"];
  private readonly List<List<string>> _raised = [];

  private BunitContext Context { get; } = new();

  [Fact]
  public void Enter_NewTerm_RaisesNewListAndLeavesTheGivenOneAlone()
  {
    var cut = Render();

    TypeAndEnter(cut, "Godot");

    cut.WaitForAssertion(() => Assert.Equal(["Unity", "Godot"], Assert.Single(_raised)));
    Assert.Equal(["Unity"], _values);
  }

  [Fact]
  public void CloseChip_RaisesRemainingTermsAndLeavesTheGivenListAlone()
  {
    var cut = Render();

    cut.Find(".mud-chip-close-button").Click();

    cut.WaitForAssertion(() => Assert.Empty(Assert.Single(_raised)));
    Assert.Equal(["Unity"], _values);
  }

  [Theory]
  [InlineData("   ")]
  [InlineData("unity")]
  public void Enter_BlankOrExistingTerm_RaisesNothing(string term)
  {
    var cut = Render();

    TypeAndEnter(cut, term);

    Assert.Empty(_raised);
  }

  public Task InitializeAsync()
  {
    return Task.CompletedTask;
  }

  // MudBlazor services are IAsyncDisposable only, and xUnit v2 disposes test classes synchronously.
  public async Task DisposeAsync()
  {
    await Context.DisposeAsync();
  }

  private IRenderedComponent<TitleTermsInput> Render()
  {
    return Context.Render<TitleTermsInput>(p => p
      .Add(c => c.Values, _values)
      .Add(c => c.ValuesChanged, (List<string> values) => _raised.Add(values))
      .Add(c => c.Class, "terms")
      .Add(c => c.ChipClass, "term")
      .Add(c => c.Label, "Terms"));
  }

  private static void TypeAndEnter(IRenderedComponent<TitleTermsInput> cut, string term)
  {
    cut.Find("input").Input(term);
    cut.Find("input").KeyDown(new KeyboardEventArgs { Key = "Enter" });
  }

  public TitleTermsInputTests()
  {
    Context.JSInterop.Mode = JSRuntimeMode.Loose;
    Context.Services.AddMudServices();
    Context.Services.AddLocalization();
  }
}
