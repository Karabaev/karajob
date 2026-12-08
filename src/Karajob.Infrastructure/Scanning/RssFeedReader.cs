using Karajob.Application.Scanning;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class RssFeedReader(HttpClient http, ILogger<RssFeedReader> logger) : IJobFeedReader
{
  public Task<JobFeedResult> ReadAsync(string feedUrl, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
