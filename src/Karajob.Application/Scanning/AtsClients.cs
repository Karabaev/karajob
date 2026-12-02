using Karajob.Domain.Companies;

namespace Karajob.Application.Scanning;

public class AtsClients(IEnumerable<IAtsClient> clients)
{
  public IAtsClient For(AtsProvider provider)
  {
    throw new NotImplementedException();
  }
}
