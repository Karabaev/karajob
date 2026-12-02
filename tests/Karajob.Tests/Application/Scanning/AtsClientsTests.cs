using Karajob.Application.Scanning;
using Karajob.Domain.Companies;

namespace Karajob.Tests.Application.Scanning;

public class AtsClientsTests
{
  [Fact]
  public void For_RegisteredProvider_ReturnsClientWithThatProvider()
  {
    var lever = new StubClient(AtsProvider.Lever);
    var ashby = new StubClient(AtsProvider.Ashby);
    var clients = new AtsClients([lever, ashby]);

    Assert.Same(ashby, clients.For(AtsProvider.Ashby));
    Assert.Same(lever, clients.For(AtsProvider.Lever));
  }

  [Fact]
  public void For_ProviderWithoutClient_ThrowsInvalidOperationException()
  {
    var clients = new AtsClients([new StubClient(AtsProvider.Lever)]);

    Assert.Throws<InvalidOperationException>(() => clients.For(AtsProvider.Workable));
  }

  private class StubClient(AtsProvider provider) : IAtsClient
  {
    public AtsProvider Provider { get; } = provider;

    public Task<AtsBoardResult> FetchPostingsAsync(AtsBoard board, CancellationToken cancellationToken = default)
    {
      return Task.FromResult(AtsBoardResult.Ok([]));
    }
  }
}
