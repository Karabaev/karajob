using Karajob.Domain.Companies;

namespace Karajob.Application.Scanning;

public class AtsClients(IEnumerable<IAtsClient> clients)
{
  private readonly IReadOnlyList<IAtsClient> clients = clients.ToList();

  public IAtsClient For(AtsProvider provider)
  {
    return clients.FirstOrDefault(c => c.Provider == provider)
      ?? throw new InvalidOperationException($"No ATS client is registered for {provider}.");
  }
}
