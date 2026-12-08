using Karajob.Application.Scanning;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class JsonLdJobPostingReader(HttpClient http, ILogger<JsonLdJobPostingReader> logger) : IJobPostingPageReader
{
  public Task<JobPostingPage?> ReadAsync(string url, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
