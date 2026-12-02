using Karajob.Domain.Companies;

namespace Karajob.Application.Scanning;

// For providers whose list response has no description: called per posting, only for postings worth keeping.
public interface IAtsDescriptionReader
{
  AtsProvider Provider { get; }

  // Markdown, or null when the posting cannot be read.
  Task<string?> FetchDescriptionAsync(AtsBoard board, string externalId, CancellationToken cancellationToken = default);
}
