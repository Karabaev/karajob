using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class LeverClient(HttpClient http, ILogger<LeverClient> logger) : AtsClientBase(http, logger)
{
  public override AtsProvider Provider => AtsProvider.Lever;

  protected override Task<IReadOnlyList<AtsPosting>> FetchAsync(AtsBoard board, CancellationToken cancellationToken)
  {
    throw new NotImplementedException();
  }
}
