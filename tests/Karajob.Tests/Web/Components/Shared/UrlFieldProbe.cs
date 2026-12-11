using Bunit;
using Microsoft.AspNetCore.Components;

namespace Karajob.Tests.Web.Components.Shared;

internal static class UrlFieldProbe
{
  public static Task TypeAsync<TComponent>(IRenderedComponent<TComponent> cut, string field, string url)
    where TComponent : IComponent
  {
    cut.WaitForAssertion(() => Assert.Single(cut.FindAll($".url-field {field} input")));
    return cut.InvokeAsync(() => cut.Find($".url-field {field} input").Input(url));
  }

  public static void AssertOpens<TComponent>(IRenderedComponent<TComponent> cut, string field, string href)
    where TComponent : IComponent
  {
    cut.WaitForAssertion(() =>
    {
      var link = Assert.Single(cut.FindAll($".url-field:has({field}) .url-field-open"));
      Assert.Equal(href, link.GetAttribute("href"));
    });
  }
}
