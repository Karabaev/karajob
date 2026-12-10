using Karajob.Web.Users;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Karajob.Web.Mcp;

public static class McpEndpoints
{
  public const string McpPath = "/mcp";

  public static IServiceCollection AddKarajobMcp(this IServiceCollection services)
  {
    services.AddMcpServer(options => options.ServerInfo = new Implementation { Name = "karajob", Version = AppVersion.Current })
      .WithHttpTransport(options =>
      {
        // Stateless runs tools in the HTTP request scope, so the scoped ProfileCurrentUser set below is the one the services see.
        options.SessionMode = HttpServerSessionMode.Stateless;
        options.ConfigureSessionOptions = SetCurrentUserAsync;
      })
      .WithTools<SearchContextTools>()
      .WithTools<CvTools>()
      .WithTools<MasterProfileTools>()
      .WithTools<CompanyTools>()
      .WithTools<VacancyTools>()
      .WithTools<TrackTools>();
    return services;
  }

  public static IEndpointRouteBuilder MapKarajobMcp(this IEndpointRouteBuilder endpoints)
  {
    endpoints.MapMcp(McpPath)
      .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = ApiTokenAuthenticationHandler.Scheme })
      .DisableAntiforgery();
    return endpoints;
  }

  // CurrentUserMiddleware runs before authorization and sees only the profile cookie; here HttpContext.User is the token owner.
  private static Task SetCurrentUserAsync(HttpContext httpContext, McpServerOptions options, CancellationToken cancellationToken)
  {
    httpContext.RequestServices.GetRequiredService<ProfileCurrentUser>().SetUser(httpContext.User);
    return Task.CompletedTask;
  }
}
