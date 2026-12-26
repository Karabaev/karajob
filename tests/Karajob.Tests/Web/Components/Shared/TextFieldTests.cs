using Bunit;
using Karajob.Web.Components.Shared;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Karajob.Tests.Web.Components.Shared;

public class TextFieldTests : IAsyncLifetime
{
  private BunitContext Context { get; } = new();

  [Fact]
  public void Render_MarksInputRequired()
  {
    var cut = Render("value", null);

    Assert.True(cut.Find("input").HasAttribute("required"));
    Assert.NotEmpty(cut.FindAll(".mud-input-required"));
  }

  [Theory]
  [InlineData("taken")]
  [InlineData("")]
  public void Blur_ErrorSetByPage_KeepsIt(string value)
  {
    var cut = Render(value, "Set by the page");

    cut.Find("input").Blur();

    Assert.Contains("Set by the page", cut.Find(".mud-input-error").TextContent);
  }

  [Fact]
  public void Blur_ErrorSetByPage_LinksErrorTextToInput()
  {
    var cut = Render("taken", "Set by the page");

    cut.Find("input").Blur();

    var ids = cut.Find("input").GetAttribute("aria-describedby")!.Split(' ');
    Assert.Contains(ids, id => id.Length > 0 && cut.FindAll($"[id='{id}']").Any(e => e.TextContent.Contains("Set by the page")));
  }

  [Fact]
  public void Blur_BlankWithoutPageError_ShowsRequiredError()
  {
    var cut = Render("", null);

    cut.Find("input").Blur();

    Assert.NotEmpty(cut.FindAll(".mud-input-error"));
  }

  [Fact]
  public void Render_PageErrorClearedAfterBlur_ShowsNoError()
  {
    var cut = Render("taken", "Set by the page");
    cut.Find("input").Blur();

    cut.Render(p => p.Add(c => c.Error, false).Add(c => c.ErrorText, null));

    Assert.Empty(cut.FindAll(".mud-input-error"));
  }

  [Fact]
  public void Render_PageErrorReplacedAfterBlur_ShowsNewText()
  {
    var cut = Render("taken", "Set by the page");
    cut.Find("input").Blur();

    cut.Render(p => p.Add(c => c.ErrorText, "Another error"));
    cut.Find("input").Blur();

    Assert.Contains("Another error", cut.Find(".mud-input-error").TextContent);
  }

  private IRenderedComponent<TextField> Render(string value, string? error)
  {
    return Context.Render<TextField>(p => p
      .Add(c => c.Label, "Slug")
      .Add(c => c.Required, true)
      .Add(c => c.Value, value)
      .Add(c => c.Error, error is not null)
      .Add(c => c.ErrorText, error));
  }

  public Task InitializeAsync() => Task.CompletedTask;

  // MudBlazor services are IAsyncDisposable only, and xUnit v2 disposes test classes synchronously.
  public async Task DisposeAsync()
  {
    await Context.DisposeAsync();
  }

  public TextFieldTests()
  {
    Context.JSInterop.Mode = JSRuntimeMode.Loose;
    Context.Services.AddMudServices();
    Context.Services.AddLocalization();
  }
}
