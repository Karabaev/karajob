using System.Net;
using System.Text;
using Karajob.Application.Notifications;
using Karajob.Infrastructure.Telegram;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace Karajob.Tests.Web;

public class TelegramCompositionTests
{
  private const string Token = "123456:test-token";

  [Fact]
  public void Host_WithoutBotToken_StartsWithDisabledNotifierAndBotStatus()
  {
    using var factory = CreateFactory(token: null, baseUrl: null);

    Assert.False(factory.Services.GetRequiredService<INotifier>().IsEnabled);
    Assert.Equal(TelegramBotState.Disabled, factory.Services.GetRequiredService<TelegramBotStatus>().Current.State);
  }

  [Fact]
  public void Host_WithTokenButNoBaseUrl_FailsToStartNamingBaseUrl()
  {
    using var factory = CreateFactory(Token, baseUrl: null);

    var exception = Record.Exception(() => factory.Services);

    Assert.NotNull(exception);
    Assert.Contains(Chain(exception), e => e is InvalidOperationException && e.Message.Contains("Karajob:BaseUrl"));
  }

  [Fact]
  public void Host_WithTokenAndBaseUrl_StartsWithEnabledNotifier()
  {
    using var factory = CreateFactory(Token, "https://karajob.example.com");

    Assert.True(factory.Services.GetRequiredService<INotifier>().IsEnabled);
  }

  private static IEnumerable<Exception> Chain(Exception exception)
  {
    for (var current = exception; current is not null; current = current.InnerException!)
    {
      yield return current;
      if (current.InnerException is null)
      {
        yield break;
      }
    }
  }

  // The polling service must never reach the real Telegram API from a test run.
  private static WebApplicationFactory<Program> CreateFactory(string? token, string? baseUrl)
  {
    return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
      builder.UseSetting("Telegram:BotToken", token ?? string.Empty);
      builder.UseSetting("Karajob:BaseUrl", baseUrl ?? string.Empty);
      builder.ConfigureServices(services =>
      {
        services.AddHttpClient<TelegramBotClient>().ConfigurePrimaryHttpMessageHandler(() => new HangingTelegramHandler());
      });
    });
  }

  private class HangingTelegramHandler : HttpMessageHandler
  {
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      if (request.RequestUri!.AbsolutePath.EndsWith("/getMe", StringComparison.Ordinal))
      {
        return Json("{\"ok\":true,\"result\":{\"username\":\"karajob_bot\",\"first_name\":\"Karajob\"}}");
      }

      await Task.Delay(Timeout.Infinite, cancellationToken);
      return Json("{\"ok\":true,\"result\":[]}");
    }

    private static HttpResponseMessage Json(string body)
    {
      return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
  }
}
