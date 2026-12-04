using Karajob.Application.Scanning;
using Karajob.Domain.Companies;

namespace Karajob.Tests.Application.Scanning;

internal class FakeAtsClient(AtsProvider provider) : IAtsClient
{
  private readonly Dictionary<string, AtsBoardResult> results = new();
  private readonly List<string> calls = [];
  private readonly HashSet<string> throwing = [];

  public AtsProvider Provider { get; } = provider;
  public IReadOnlyList<string> Calls => calls;

  public void Returns(string boardSlug, AtsBoardResult result)
  {
    results[boardSlug] = result;
  }

  public void Throws(string boardSlug)
  {
    throwing.Add(boardSlug);
  }

  public int CallCount(string boardSlug)
  {
    return calls.Count(c => c == boardSlug);
  }

  public Task<AtsBoardResult> FetchPostingsAsync(AtsBoard board, CancellationToken cancellationToken = default)
  {
    calls.Add(board.Slug);
    if (throwing.Contains(board.Slug)) throw new InvalidOperationException("client bug");

    return Task.FromResult(results.GetValueOrDefault(board.Slug) ?? AtsBoardResult.Ok([]));
  }
}
