using Karajob.Application.Common;

namespace Karajob.Web.Components.Shared;

// Every edit is applied to freshly read stored values, so it neither carries another field's invalid text
// nor reverts what another tab, the scanner or MCP has changed since the page was opened.
public class FieldAutosave<TDetails, TInput>(
  TDetails details,
  Func<Task<TDetails?>> load,
  Func<TDetails, TInput> toInput,
  Func<TInput, Task<TDetails>> update)
  where TDetails : class
{
  private readonly SemaphoreSlim _gate = new(1, 1);
  private bool _saved;

  public TDetails Details { get; private set; } = details;
  public IReadOnlyDictionary<string, string> Errors { get; private set; } = new Dictionary<string, string>();
  public string? LastError { get; private set; }
  public bool ShowSaved => _saved && Errors.Count == 0;
  public bool NotFound { get; private set; }

  public Task<bool> SaveAsync(Func<TInput, TInput> edit, params string[] fields)
  {
    return RunAsync(async () => await update(edit(toInput(await ReloadAsync()))), fields);
  }

  // Changes made through other service calls share the queue: a slow one returning older details would undo a save made meanwhile.
  public async Task<bool> RunAsync(Func<Task<TDetails>> change, params string[] fields)
  {
    await _gate.WaitAsync();
    try
    {
      Details = await change();
      Errors = ErrorsExcept(fields);
      LastError = null;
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
      LastError = exception.Errors.Values.First();
      _saved = false;
      return false;
    }
    catch (KeyNotFoundException)
    {
      LastError = null;
      NotFound = true;
      return false;
    }
    finally
    {
      _gate.Release();
    }
  }

  public async Task<TDetails> ReloadAsync()
  {
    return await load() ?? throw new KeyNotFoundException("The edited record was not found.");
  }

  // Waits for the queued saves, so none of them writes to a record deleted under it.
  public async Task DeleteAsync(Func<Task> delete)
  {
    await _gate.WaitAsync();
    try
    {
      await delete();
    }
    finally
    {
      _gate.Release();
    }
  }

  public void ClearErrors(params string[] fields)
  {
    Errors = Errors.Where(e => !fields.Contains(e.Key)).ToDictionary();
  }

  private Dictionary<string, string> ErrorsExcept(string[] fields)
  {
    return Errors.Where(e => e.Key.Length > 0 && !fields.Contains(e.Key)).ToDictionary();
  }
}
