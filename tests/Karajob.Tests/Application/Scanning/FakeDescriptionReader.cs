using Karajob.Application.Scanning;
using Karajob.Domain.Companies;

namespace Karajob.Tests.Application.Scanning;

internal class FakeDescriptionReader(AtsProvider provider) : IAtsDescriptionReader
{
  private readonly Dictionary<string, string?> descriptions = new();
  private readonly List<(string BoardSlug, string ExternalId)> calls = [];

  public AtsProvider Provider { get; } = provider;
  public IReadOnlyList<(string BoardSlug, string ExternalId)> Calls => calls;

  public void Returns(string externalId, string? description)
  {
    descriptions[externalId] = description;
  }

  public Task<string?> FetchDescriptionAsync(AtsBoard board, string externalId, CancellationToken cancellationToken = default)
  {
    calls.Add((board.Slug, externalId));
    return Task.FromResult(descriptions.GetValueOrDefault(externalId));
  }
}
