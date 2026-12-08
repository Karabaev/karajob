using Karajob.Application.Scanning;

namespace Karajob.Tests.Application.Scanning;

internal class FakeJobPostingPageReader : IJobPostingPageReader
{
  private readonly Dictionary<string, JobPostingPage> pages = new();
  private readonly List<string> calls = [];

  public IReadOnlyList<string> Calls => calls;

  public void Returns(string url, JobPostingPage page)
  {
    pages[url] = page;
  }

  public Task<JobPostingPage?> ReadAsync(string url, CancellationToken cancellationToken = default)
  {
    calls.Add(url);
    return Task.FromResult(pages.GetValueOrDefault(url));
  }
}
