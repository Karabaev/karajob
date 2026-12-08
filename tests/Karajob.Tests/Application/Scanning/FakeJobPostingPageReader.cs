using Karajob.Application.Scanning;

namespace Karajob.Tests.Application.Scanning;

internal class FakeJobPostingPageReader : IJobPostingPageReader
{
  private readonly Dictionary<string, JobPostingPage> pages = new();
  private readonly List<string> calls = [];
  private readonly HashSet<string> throwing = [];

  public IReadOnlyList<string> Calls => calls;

  public void Returns(string url, JobPostingPage page)
  {
    pages[url] = page;
  }

  public void Throws(string url)
  {
    throwing.Add(url);
  }

  public Task<JobPostingPage?> ReadAsync(string url, CancellationToken cancellationToken = default)
  {
    calls.Add(url);
    if (throwing.Contains(url)) throw new InvalidOperationException("reader bug");

    return Task.FromResult(pages.GetValueOrDefault(url));
  }
}
