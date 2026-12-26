using System.Runtime.ExceptionServices;
using Bunit;

namespace Karajob.Tests.Web.Components.Shared;

internal static class StoredDataExtensions
{
  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
  private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

  // The test database is one connection: reading on the renderer's thread keeps it from being used while the page saves.
  // Returns the last value read when the time runs out, so the caller's assertion shows what is actually stored.
  public static async Task<T> WaitForStoredAsync<T>(this BunitContext context, Func<Task<T>> read, Func<T, bool> done)
  {
    var deadline = DateTime.UtcNow + Timeout;
    var found = await context.Renderer.Dispatcher.InvokeAsync(read);
    while (DateTime.UtcNow < deadline && !done(found))
    {
      // A page that failed never saves, and only the renderer knows why.
      if (context.Renderer.UnhandledException is { IsCompletedSuccessfully: true } failure)
      {
        ExceptionDispatchInfo.Throw(await failure);
      }

      await Task.Delay(PollInterval);
      found = await context.Renderer.Dispatcher.InvokeAsync(read);
    }

    return found;
  }
}
