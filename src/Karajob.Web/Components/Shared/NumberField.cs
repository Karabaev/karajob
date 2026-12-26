using MudBlazor;

namespace Karajob.Web.Components.Shared;

// MudNumericField comes with its own validation, which silently clamps the typed number to Min/Max
// and, when the field loses focus, drops an Error set by the page.
public class NumberField<T> : MudNumericField<T>
{
  public NumberField()
  {
    Validation = null;
  }
}
