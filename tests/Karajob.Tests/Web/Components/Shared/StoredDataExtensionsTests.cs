using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Karajob.Tests.Web.Components.Shared;

public class StoredDataExtensionsTests : BunitContext
{
  [Fact]
  public async Task WaitForStoredAsync_Polling_ReadsOnRendererThread()
  {
    var reads = 0;
    var onRenderer = true;

    var found = await this.WaitForStoredAsync(
      () =>
      {
        onRenderer &= Renderer.Dispatcher.CheckAccess();
        return Task.FromResult(++reads);
      },
      value => value == 3);

    Assert.Equal(3, found);
    Assert.True(onRenderer);
  }

  [Fact]
  public async Task WaitForStoredAsync_PageSaveFailed_ThrowsPageException()
  {
    var cut = Render<FailingPage>();
    cut.Find("button").Click();

    var exception = await Assert.ThrowsAsync<InvalidOperationException>(
      () => this.WaitForStoredAsync(() => Task.FromResult("old"), value => value == "new"));

    Assert.Equal("save failed", exception.Message);
  }

  private class FailingPage : ComponentBase
  {
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
      builder.OpenElement(0, "button");
      builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, SaveAsync));
      builder.CloseElement();
    }

    private static async Task SaveAsync()
    {
      await Task.Delay(50);
      throw new InvalidOperationException("save failed");
    }
  }
}
