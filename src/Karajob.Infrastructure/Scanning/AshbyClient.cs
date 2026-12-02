using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class AshbyClient(HttpClient http, ILogger<AshbyClient> logger) : AtsClientBase(http, logger)
{
  public override AtsProvider Provider => AtsProvider.Ashby;

  protected override Task<IReadOnlyList<AtsPosting>> FetchAsync(AtsBoard board, CancellationToken cancellationToken)
  {
    throw new NotImplementedException();
  }
}
