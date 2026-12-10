using Bunit;
using Karajob.Web.Components.Companies;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Karajob.Tests.Web.Components.Companies;

public class CompanyLabelTests : IAsyncLifetime
{
  private const string IconUrl = "https://pixel-forge.example/favicon.ico";

  private readonly BunitContext context = new();

  [Fact]
  public void Render_Name_ShowsIconBeforeName()
  {
    var cut = context.Render<CompanyLabel>(p => p.Add(c => c.Name, "Pixel Forge"));

    var root = cut.Find(".company-label");
    Assert.Contains("company-icon", root.FirstElementChild!.ClassList);
    Assert.EndsWith("Pixel Forge", root.TextContent.Trim());
  }

  [Fact]
  public void Render_IconUrl_ShowsImage()
  {
    var cut = context.Render<CompanyLabel>(p => p
      .Add(c => c.Name, "Pixel Forge")
      .Add(c => c.IconUrl, IconUrl));

    Assert.Equal(IconUrl, cut.Find(".company-label .company-icon img").GetAttribute("src"));
  }

  [Fact]
  public void Render_NoIconUrl_ShowsLetterAvatarWithoutImage()
  {
    var cut = context.Render<CompanyLabel>(p => p.Add(c => c.Name, "Pixel Forge"));

    var icon = cut.Find(".company-label .company-icon");
    Assert.Equal("P", icon.TextContent.Trim());
    Assert.Null(icon.QuerySelector("img"));
  }

  [Fact]
  public void Render_Icon_IsSmall()
  {
    var cut = context.Render<CompanyLabel>(p => p.Add(c => c.Name, "Pixel Forge"));

    Assert.Equal(Size.Small, cut.FindComponent<CompanyIcon>().Instance.Size);
  }

  [Fact]
  public void Render_ChildContent_ReplacesNameAndKeepsIcon()
  {
    var cut = context.Render<CompanyLabel>(p => p
      .Add(c => c.Name, "Pixel Forge")
      .AddChildContent("<strong>Custom text</strong>"));

    var root = cut.Find(".company-label");
    Assert.NotNull(root.QuerySelector(".company-icon"));
    Assert.Equal("Custom text", root.QuerySelector("strong")!.TextContent);
    Assert.DoesNotContain("Pixel Forge", root.TextContent);
  }

  public Task InitializeAsync()
  {
    return Task.CompletedTask;
  }

  // MudBlazor services are IAsyncDisposable only, and xUnit v2 disposes test classes synchronously.
  public async Task DisposeAsync()
  {
    await context.DisposeAsync();
  }

  public CompanyLabelTests()
  {
    context.JSInterop.Mode = JSRuntimeMode.Loose;
    context.Services.AddMudServices();
    context.Services.AddLocalization();
  }
}
