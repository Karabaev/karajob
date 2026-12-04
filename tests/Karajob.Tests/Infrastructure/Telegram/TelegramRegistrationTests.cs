using Karajob.Application.Notifications;
using Karajob.Infrastructure.Telegram;
using Microsoft.Extensions.DependencyInjection;

namespace Karajob.Tests.Infrastructure.Telegram;

public class TelegramRegistrationTests
{
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void AddKarajobTelegram_BlankToken_ResolvesDisabledNullNotifier(string? token)
  {
    using var provider = Build(token);

    var notifier = provider.GetRequiredService<INotifier>();

    Assert.IsType<NullNotifier>(notifier);
    Assert.False(notifier.IsEnabled);
  }

  [Fact]
  public void AddKarajobTelegram_Token_ResolvesEnabledTelegramNotifier()
  {
    using var provider = Build("123456:token");

    var notifier = provider.GetRequiredService<INotifier>();

    Assert.IsType<TelegramNotifier>(notifier);
    Assert.True(notifier.IsEnabled);
  }

  [Fact]
  public void AddKarajobTelegram_Token_ResolvesBotClient()
  {
    using var provider = Build("123456:token");

    Assert.NotNull(provider.GetService<TelegramBotClient>());
  }

  // The polling service keeps one client for the whole process, so the handler must recycle its connections itself to follow DNS changes.
  [Fact]
  public void AddKarajobTelegram_Token_PrimaryHandlerRecyclesConnections()
  {
    using var provider = Build("123456:token");

    var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(nameof(TelegramBotClient));
    while (handler is DelegatingHandler delegating)
    {
      handler = delegating.InnerHandler!;
    }

    var primary = Assert.IsType<SocketsHttpHandler>(handler);
    Assert.True(primary.PooledConnectionLifetime > TimeSpan.Zero);
    Assert.True(primary.PooledConnectionLifetime <= TimeSpan.FromMinutes(15));
  }

  private static ServiceProvider Build(string? token)
  {
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddKarajobTelegram(new TelegramOptions { BotToken = token });
    return services.BuildServiceProvider();
  }
}
