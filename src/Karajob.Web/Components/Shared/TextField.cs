using MudBlazor;

namespace Karajob.Web.Components.Shared;

// A Required MudBlazor input validates itself when it loses focus and overwrites an Error set by the page.
// Here the page's error wins; without one the built-in "Required" error still works.
public class TextField : MudTextField<string>
{
  protected override async Task ValidateValue()
  {
    await base.ValidateValue();
    if (!ErrorState.RenderValue) return;

    await ErrorState.SetValueAsync(true);
    await ErrorTextState.SetValueAsync(ErrorTextState.RenderValue);
    await ErrorIdState.SetValueAsync(ErrorIdState.RenderValue ?? Guid.NewGuid().ToString());
  }
}
