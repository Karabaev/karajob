using Karajob.Application.Scanning;
using Microsoft.Extensions.DependencyInjection;

namespace Karajob.Infrastructure.Scanning;

public static class AtsServiceCollectionExtensions
{
  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

  public static IServiceCollection AddKarajobAtsClients(this IServiceCollection services)
  {
    AddClient<GreenhouseClient>(services);
    AddClient<LeverClient>(services);
    AddClient<AshbyClient>(services);
    AddClient<WorkableClient>(services);
    AddClient<SmartRecruitersClient>(services);
    services.AddTransient<IAtsDescriptionReader>(sp => sp.GetRequiredService<SmartRecruitersClient>());
    services.AddTransient<AtsClients>();
    return services;
  }

  private static void AddClient<TClient>(IServiceCollection services) where TClient : class, IAtsClient
  {
    services.AddHttpClient<TClient>(client =>
    {
      client.Timeout = Timeout;
      client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Karajob/1.0)");
      client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    });
    services.AddTransient<IAtsClient>(sp => sp.GetRequiredService<TClient>());
  }
}
