using Karajob.Application.Companies;

namespace Karajob.Tests.Application.Companies;

internal class StubSiteIconReader : ISiteIconReader
{
  public SiteIcon? Icon { get; set; }
  public List<string> RequestedUrls { get; } = [];
  public Task Gate { get; set; } = Task.CompletedTask;

  public async Task<SiteIcon?> ReadIconAsync(string pageUrl, CancellationToken cancellationToken = default)
  {
    RequestedUrls.Add(pageUrl);
    await Gate;
    return Icon;
  }
}
