namespace Karajob.Web.Components.Shared;

public class FieldAutosave<TDetails, TInput>(
  TDetails details,
  Func<TDetails, TInput> toInput,
  Func<TInput, Task<TDetails>> update)
  where TDetails : class
{
  public TDetails Details { get; private set; } = details;
  public IReadOnlyDictionary<string, string> Errors { get; private set; } = new Dictionary<string, string>();
  public bool ShowSaved { get; private set; }
  public bool NotFound { get; private set; }

  public Task<bool> SaveAsync(Func<TInput, TInput> edit, params string[] fields)
  {
    throw new NotImplementedException();
  }

  public void Replace(TDetails fresh)
  {
    throw new NotImplementedException();
  }
}
