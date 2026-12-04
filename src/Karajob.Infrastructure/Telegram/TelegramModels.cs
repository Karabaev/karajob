namespace Karajob.Infrastructure.Telegram;

public record TelegramBotInfo(string Username, string Name);

public record TelegramUpdate(long UpdateId, long? ChatId, string? Text);

public class TelegramApiException(string message) : Exception(message);
