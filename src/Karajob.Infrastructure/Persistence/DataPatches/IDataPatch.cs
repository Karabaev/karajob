namespace Karajob.Infrastructure.Persistence.DataPatches;

// A C# data migration: runs once after the schema migrations, recorded in __DataPatches by Number.
public interface IDataPatch
{
  int Number { get; }
  string Name { get; }

  Task ApplyAsync(KarajobDbContext context, CancellationToken cancellationToken);
}
