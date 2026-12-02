using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class GreenhouseClient(HttpClient http, ILogger<GreenhouseClient> logger) : AtsClientBase(http, logger)
{
  public override AtsProvider Provider => AtsProvider.Greenhouse;

  protected override Task<IReadOnlyList<AtsPosting>> FetchAsync(AtsBoard board, CancellationToken cancellationToken)
  {
    throw new NotImplementedException();
  }
}
