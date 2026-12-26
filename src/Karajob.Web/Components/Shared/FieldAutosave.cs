using Karajob.Application.Common;

namespace Karajob.Web.Components.Shared;

// Every edit is applied to the last saved values, so an invalid field never blocks or leaks into the save of another one.
public class FieldAutosave<TDetails, TInput>(
  TDetails details,
  Func<TDetails, TInput> toInput,
  Func<TInput, Task<TDetails>> update)
  where TDetails : class
{
  private readonly SemaphoreSlim _gate = new(1, 1);
  private bool _saved;

  public TDetails Details { get; private set; } = details;
  public IReadOnlyDictionary<string, string> Errors { get; private set; } = new Dictionary<string, string>();
  public bool ShowSaved => _saved && Errors.Count == 0;
  public bool NotFound { get; private set; }

  public async Task<bool> SaveAsync(Func<TInput, TInput> edit, params string[] fields)
  {
    await _gate.WaitAsync();
    try
    {
      Details = await update(edit(toInput(Details)));
      Errors = ErrorsExcept(fields);
      _saved = true;
      return true;
    }
    catch (ValidationFailedException exception)
    {
      var errors = ErrorsExcept(fields);
      foreach (var (field, message) in exception.Errors)
      {
        errors[field] = message;
      }

      Errors = errors;
      _saved = false;
      return false;
    }
    catch (KeyNotFoundException)
    {
      NotFound = true;
      return false;
    }
    finally
    {
      _gate.Release();
    }
  }

  public void Replace(TDetails fresh)
  {
    Details = fresh;
  }

  private Dictionary<string, string> ErrorsExcept(string[] fields)
  {
    return Errors.Where(e => e.Key.Length > 0 && !fields.Contains(e.Key)).ToDictionary();
  }
}
