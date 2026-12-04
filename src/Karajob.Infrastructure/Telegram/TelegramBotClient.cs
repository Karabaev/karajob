using System.Net.Http.Json;
using System.Text.Json;

namespace Karajob.Infrastructure.Telegram;

// Bot API over HTTPS, outbound only. Every method throws TelegramApiException on ok=false, a non-2xx status or an unreadable body.
// The token is part of the request URL, so exception messages never include request URIs or HttpRequestException text.
public class TelegramBotClient(HttpClient http, TelegramOptions options)
{
  private const string ApiBase = "https://api.telegram.org/bot";

  public async Task<TelegramBotInfo> GetMeAsync(CancellationToken cancellationToken = default)
  {
    var result = await CallAsync("getMe", new Dictionary<string, object?>(), cancellationToken);
    return Parse(() => new TelegramBotInfo(
      result.GetProperty("username").GetString()!,
      result.GetProperty("first_name").GetString()!));
  }

  // Long poll: the request itself waits up to timeoutSeconds for an update.
  public async Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long? offset, int timeoutSeconds, CancellationToken cancellationToken = default)
  {
    var payload = new Dictionary<string, object?>
    {
      ["timeout"] = timeoutSeconds,
      ["allowed_updates"] = new[] { "message" }
    };
    if (offset is not null)
    {
      payload["offset"] = offset.Value;
    }

    var result = await CallAsync("getUpdates", payload, cancellationToken);
    return Parse(() => (IReadOnlyList<TelegramUpdate>)result.EnumerateArray().Select(ParseUpdate).ToList());
  }

  public async Task SendMessageAsync(long chatId, string htmlText, CancellationToken cancellationToken = default)
  {
    await CallAsync("sendMessage", new Dictionary<string, object?>
    {
      ["chat_id"] = chatId,
      ["text"] = htmlText,
      ["parse_mode"] = "HTML",
      ["disable_web_page_preview"] = true
    }, cancellationToken);
  }

  private static TelegramUpdate ParseUpdate(JsonElement update)
  {
    var updateId = update.GetProperty("update_id").GetInt64();
    if (!update.TryGetProperty("message", out var message))
    {
      return new TelegramUpdate(updateId, null, null);
    }

    // A message of an unexpected shape must not fail the whole batch: the offset has to move past it, or polling replays it forever.
    try
    {
      var chatId = message.GetProperty("chat").GetProperty("id").GetInt64();
      var text = message.TryGetProperty("text", out var textElement) ? textElement.GetString() : null;
      return new TelegramUpdate(updateId, chatId, text);
    }
    catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or FormatException)
    {
      return new TelegramUpdate(updateId, null, null);
    }
  }

  private static T Parse<T>(Func<T> parse)
  {
    try
    {
      return parse();
    }
    catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or FormatException)
    {
      throw new TelegramApiException("Telegram returned an unexpected response.");
    }
  }

  private async Task<JsonElement> CallAsync(string method, Dictionary<string, object?> payload, CancellationToken cancellationToken)
  {
    HttpResponseMessage response;
    try
    {
      response = await http.PostAsJsonAsync($"{ApiBase}{options.BotToken}/{method}", payload, cancellationToken);
    }
    catch (HttpRequestException ex)
    {
      throw new TelegramApiException($"Telegram request '{method}' failed: {(ex.StatusCode is { } code ? (int)code : "network error")}.");
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      throw new TelegramApiException($"Telegram request '{method}' timed out.");
    }

    using (response)
    {
      var body = await response.Content.ReadAsStringAsync(cancellationToken);
      JsonDocument? document = null;
      try
      {
        document = JsonDocument.Parse(body);
      }
      catch (JsonException)
      {
      }

      using (document)
      {
        var root = document?.RootElement;
        var isObject = root is { ValueKind: JsonValueKind.Object };
        var ok = isObject && root!.Value.TryGetProperty("ok", out var okElement) && okElement.ValueKind == JsonValueKind.True;
        if (!response.IsSuccessStatusCode || !ok)
        {
          var description = isObject && root!.Value.TryGetProperty("description", out var d) && d.ValueKind == JsonValueKind.String
            ? d.GetString()
            : null;
          throw new TelegramApiException($"Telegram request '{method}' failed with status {(int)response.StatusCode}{(description is null ? "." : $": {description}")}");
        }

        if (!root!.Value.TryGetProperty("result", out var result))
        {
          throw new TelegramApiException("Telegram returned an unexpected response.");
        }

        return result.Clone();
      }
    }
  }
}
