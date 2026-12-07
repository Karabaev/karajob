namespace Karajob.Infrastructure.Persistence.DataPatches;

public interface IDataPatch
{
  int Number { get; }
  string Name { get; }

  Task ApplyAsync(KarajobDbContext context, CancellationToken cancellationToken);
}
