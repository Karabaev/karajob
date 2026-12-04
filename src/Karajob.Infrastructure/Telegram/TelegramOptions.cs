namespace Karajob.Infrastructure.Telegram;

public class TelegramOptions
{
  public const string SectionName = "Telegram";

  public string? BotToken { get; init; }
}
