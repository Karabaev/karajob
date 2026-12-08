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
    services.AddHttpClient<IJobFeedReader, RssFeedReader>(client => Configure(client, "application/rss+xml, application/atom+xml, application/xml;q=0.9, */*;q=0.8"));
    services.AddHttpClient<IJobPostingPageReader, JsonLdJobPostingReader>(client => Configure(client, "text/html"));
    return services;
  }

  private static void AddClient<TClient>(IServiceCollection services) where TClient : class, IAtsClient
  {
    services.AddHttpClient<TClient>(client => Configure(client, "application/json"));
    services.AddTransient<IAtsClient>(sp => sp.GetRequiredService<TClient>());
  }

  private static void Configure(HttpClient client, string accept)
  {
    client.Timeout = Timeout;
    client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Karajob/1.0)");
    client.DefaultRequestHeaders.Accept.ParseAdd(accept);
  }
}
