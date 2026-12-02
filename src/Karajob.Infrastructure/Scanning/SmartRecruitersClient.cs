using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class SmartRecruitersClient(HttpClient http, ILogger<SmartRecruitersClient> logger) : AtsClientBase(http, logger), IAtsDescriptionReader
{
  public override AtsProvider Provider => AtsProvider.SmartRecruiters;

  protected override Task<IReadOnlyList<AtsPosting>> FetchAsync(AtsBoard board, CancellationToken cancellationToken)
  {
    throw new NotImplementedException();
  }

  public Task<string?> FetchDescriptionAsync(AtsBoard board, string externalId, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
