using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Persistence.DataPatches;

public class DataPatchRunner(IEnumerable<IDataPatch> patches, TimeProvider timeProvider, ILogger<DataPatchRunner> logger)
{
  /// <summary>Applies every patch not yet recorded in __DataPatches, in Number order, each in its own transaction.</summary>
  /// <exception cref="InvalidOperationException">Two patches share a Number.</exception>
  public async Task RunAsync(KarajobDbContext context, CancellationToken cancellationToken = default)
  {
    var ordered = patches.OrderBy(p => p.Number).ToList();
    var duplicate = ordered.GroupBy(p => p.Number).FirstOrDefault(g => g.Count() > 1);
    if (duplicate is not null)
    {
      throw new InvalidOperationException($"Data patch number {duplicate.Key} is used by more than one patch.");
    }

    var applied = (await context.AppliedDataPatches.Select(p => p.Number).ToListAsync(cancellationToken)).ToHashSet();
    var pending = ordered.Where(p => !applied.Contains(p.Number)).ToList();
    if (pending.Count == 0)
    {
      logger.LogInformation("No pending data patches");
      return;
    }

    foreach (var patch in pending)
    {
      await ApplyAsync(context, patch, cancellationToken);
      logger.LogInformation("Applied data patch {Number} {Name}", patch.Number, patch.Name);
    }
  }

  private async Task ApplyAsync(KarajobDbContext context, IDataPatch patch, CancellationToken cancellationToken)
  {
    await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
    try
    {
      await patch.ApplyAsync(context, cancellationToken);
      context.AppliedDataPatches.Add(new AppliedDataPatch(patch.Number, patch.Name, timeProvider.GetUtcNow().UtcDateTime));
      await context.SaveChangesAsync(cancellationToken);
      await transaction.CommitAsync(cancellationToken);
    }
    catch
    {
      context.ChangeTracker.Clear();
      logger.LogError("Data patch {Number} {Name} failed and was rolled back", patch.Number, patch.Name);
      throw;
    }
  }
}
