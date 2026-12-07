using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Persistence.DataPatches;

public class DataPatchRunner(IEnumerable<IDataPatch> patches, TimeProvider timeProvider, ILogger<DataPatchRunner> logger)
{
  /// <summary>Applies every patch not yet recorded in __DataPatches, in Number order, each in its own transaction.</summary>
  /// <exception cref="InvalidOperationException">Two patches share a Number.</exception>
  public Task RunAsync(KarajobDbContext context, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
