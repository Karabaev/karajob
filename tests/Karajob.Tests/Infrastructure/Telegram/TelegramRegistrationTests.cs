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

  private static ServiceProvider Build(string? token)
  {
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddKarajobTelegram(new TelegramOptions { BotToken = token });
    return services.BuildServiceProvider();
  }
}
