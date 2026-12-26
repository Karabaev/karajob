using MudBlazor;

namespace Karajob.Web.Components.Shared;

// Keeps an Error set by the page, see TextField.
public class AutocompleteField<T> : MudAutocomplete<T>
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
