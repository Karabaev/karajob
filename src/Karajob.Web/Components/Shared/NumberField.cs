using MudBlazor;

namespace Karajob.Web.Components.Shared;

// For fields whose errors come from the page. MudNumericField validates itself when it loses focus
// and then drops the Error the page has set. Leave Min and Max unset: they silently clamp typed numbers.
public class NumberField<T> : MudNumericField<T>
{
  protected override Task ValidateValue()
  {
    return Task.CompletedTask;
  }
}
