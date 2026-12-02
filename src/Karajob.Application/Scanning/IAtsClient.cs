using Karajob.Domain.Companies;

namespace Karajob.Application.Scanning;

public interface IAtsClient
{
  AtsProvider Provider { get; }

  // Never throws for a broken board (HTTP error, timeout, bad JSON): it returns a failed result. Caller cancellation propagates.
  Task<AtsBoardResult> FetchPostingsAsync(AtsBoard board, CancellationToken cancellationToken = default);
}
