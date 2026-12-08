using Karajob.Application.Scanning;

namespace Karajob.Tests.Application.Scanning;

internal class FakeJobFeedReader : IJobFeedReader
{
  private readonly Dictionary<string, JobFeedResult> results = new();
  private readonly List<string> calls = [];
  private readonly HashSet<string> throwing = [];

  public IReadOnlyList<string> Calls => calls;

  public void Returns(string feedUrl, JobFeedResult result)
  {
    results[feedUrl] = result;
  }

  public void Throws(string feedUrl)
  {
    throwing.Add(feedUrl);
  }

  public Task<JobFeedResult> ReadAsync(string feedUrl, CancellationToken cancellationToken = default)
  {
    calls.Add(feedUrl);
    if (throwing.Contains(feedUrl)) throw new InvalidOperationException("reader bug");

    return Task.FromResult(results.GetValueOrDefault(feedUrl) ?? JobFeedResult.Ok([]));
  }
}
