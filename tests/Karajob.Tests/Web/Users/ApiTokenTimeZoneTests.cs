using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Karajob.Application.Users;
using Karajob.Domain.Common;
using Karajob.Web.Users;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Karajob.Tests.Web.Users;

public class ApiTokenTimeZoneTests : IClassFixture<WebApplicationFactory<Program>>
{
  private const string InboxPath = "/api/inbox";
  private const string TokenOwnerZone = "Asia/Tokyo";
  private const string CookieOwnerZone = "America/Los_Angeles";

  private readonly WebApplicationFactory<Program> _factory;
  private readonly RequestTimeZoneCapture _capture = new();

  [Fact]
  public async Task Post_TokenOnly_UsesTokenOwnersTimeZone()
  {
    var owner = await CreateProfileAsync("Tokyo token", TokenOwnerZone);
    var token = await IssueTokenAsync(owner.Id);
    var client = ProfileClient.CreateClient(_factory);

    var response = await PostAsync(client, token);

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    Assert.Equal(owner.Id, _capture.UserId);
    Assert.Equal(UserTime.Find(TokenOwnerZone).Id, _capture.TimeZone?.Id);
  }

  [Fact]
  public async Task Post_CookieOfOneProfileAndTokenOfAnother_UsesTokenOwnersTimeZone()
  {
    var cookieOwner = await CreateProfileAsync("Cookie owner", CookieOwnerZone);
    var tokenOwner = await CreateProfileAsync("Token owner", TokenOwnerZone);
    var token = await IssueTokenAsync(tokenOwner.Id);
    var client = await ProfileClient.AuthenticatedClientAsync(_factory, cookieOwner.Id);

    var response = await PostAsync(client, token);

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    Assert.Equal(tokenOwner.Id, _capture.UserId);
    Assert.Equal(UserTime.Find(TokenOwnerZone).Id, _capture.TimeZone?.Id);
  }

  private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string token)
  {
    var url = $"https://jobs.example/api-time-zone/{Guid.NewGuid():N}";
    var request = new HttpRequestMessage(HttpMethod.Post, InboxPath)
    {
      Content = new StringContent(JsonSerializer.Serialize(new { url }), Encoding.UTF8, "application/json"),
    };
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    return await client.SendAsync(request);
  }

  private async Task<UserDto> CreateProfileAsync(string name, string timeZoneId)
  {
    using var scope = _factory.Services.CreateScope();
    return await scope.ServiceProvider.GetRequiredService<UserService>().CreateAsync(new UserInput(name, "#26a69a", timeZoneId));
  }

  private async Task<string> IssueTokenAsync(Guid userId)
  {
    using var scope = _factory.Services.CreateScope();
    return await scope.ServiceProvider.GetRequiredService<UserService>().IssueApiTokenAsync(userId);
  }

  public ApiTokenTimeZoneTests(WebApplicationFactory<Program> factory)
  {
    _factory = factory.WithWebHostBuilder(builder =>
      builder.ConfigureServices(services => services.AddSingleton<IStartupFilter>(new CaptureStartupFilter(_capture))));
  }

  private class RequestTimeZoneCapture
  {
    public Guid? UserId { get; set; }
    public TimeZoneInfo? TimeZone { get; set; }
  }

  // Reads the scoped current user after the endpoint has run, i.e. the state the request's services actually saw.
  private class CaptureStartupFilter(RequestTimeZoneCapture capture) : IStartupFilter
  {
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
      return app =>
      {
        app.Use(async (HttpContext context, RequestDelegate nextMiddleware) =>
        {
          await nextMiddleware(context);
          if (!context.Request.Path.StartsWithSegments(InboxPath)) return;

          var currentUser = context.RequestServices.GetRequiredService<ProfileCurrentUser>();
          capture.UserId = currentUser.UserId;
          capture.TimeZone = currentUser.TimeZone;
        });
        next(app);
      };
    }
  }
}
