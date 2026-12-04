namespace Karajob.Infrastructure.Telegram;

// Bot API over HTTPS, outbound only. Every method throws TelegramApiException on ok=false, a non-2xx status or an unreadable body.
public class TelegramBotClient(HttpClient http, TelegramOptions options)
{
  public Task<TelegramBotInfo> GetMeAsync(CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  // Long poll: the request itself waits up to timeoutSeconds for an update.
  public Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long? offset, int timeoutSeconds, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  public Task SendMessageAsync(long chatId, string htmlText, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
