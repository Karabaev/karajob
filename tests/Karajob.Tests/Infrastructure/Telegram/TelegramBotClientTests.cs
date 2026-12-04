using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Karajob.Infrastructure.Telegram;

namespace Karajob.Tests.Infrastructure.Telegram;

public class TelegramBotClientTests
{
  private const string Token = "123456:SECRET-token_value";

  [Fact]
  public async Task GetMeAsync_CallsGetMeEndpointWithToken()
  {
    var handler = StubTelegramHandler.Ok("{\"username\":\"karajob_bot\",\"first_name\":\"Karajob\"}");

    await CreateClient(handler).GetMeAsync();

    var request = Assert.Single(handler.Requests);
    Assert.Equal($"https://api.telegram.org/bot{Token}/getMe", request.RequestUri!.AbsoluteUri);
  }

  [Fact]
  public async Task GetMeAsync_ParsesUsernameAndFirstName()
  {
    var handler = StubTelegramHandler.Ok("{\"id\":1,\"is_bot\":true,\"username\":\"karajob_bot\",\"first_name\":\"Karajob\"}");

    var info = await CreateClient(handler).GetMeAsync();

    Assert.Equal("karajob_bot", info.Username);
    Assert.Equal("Karajob", info.Name);
  }

  [Fact]
  public async Task GetUpdatesAsync_CallsGetUpdatesEndpointSendingOffsetAndTimeout()
  {
    var handler = StubTelegramHandler.Ok("[]");

    await CreateClient(handler).GetUpdatesAsync(42, 25);

    var text = handler.RequestText();
    Assert.StartsWith($"https://api.telegram.org/bot{Token}/getUpdates", text);
    Assert.Matches(new Regex("offset(=|\"\\s*:\\s*)42(?!\\d)"), text);
    Assert.Matches(new Regex("timeout(=|\"\\s*:\\s*)25(?!\\d)"), text);
  }

  [Fact]
  public async Task GetUpdatesAsync_OneMalformedUpdate_StillReturnsEveryUpdateId()
  {
    var handler = StubTelegramHandler.Ok("""
      [
        {"update_id":10,"message":{"chat":{"id":7},"text":"/start abc"}},
        {"update_id":11,"message":{"chat":{"title":"no id"},"text":"broken"}},
        {"update_id":12,"message":{"chat":{"id":"not a number"},"text":"broken too"}},
        {"update_id":13,"message":{"chat":{"id":9},"text":"hello"}}
      ]
      """);

    var updates = await CreateClient(handler).GetUpdatesAsync(null, 25);

    Assert.Equal([10L, 11L, 12L, 13L], updates.Select(u => u.UpdateId));
    Assert.Equal(7, updates[0].ChatId);
    Assert.Null(updates[1].ChatId);
    Assert.Null(updates[1].Text);
    Assert.Null(updates[2].ChatId);
    Assert.Equal(9, updates[3].ChatId);
    Assert.Equal("hello", updates[3].Text);
  }

  [Fact]
  public async Task GetUpdatesAsync_NullOffset_DoesNotSendOffset()
  {
    var handler = StubTelegramHandler.Ok("[]");

    await CreateClient(handler).GetUpdatesAsync(null, 25);

    Assert.DoesNotContain("offset", handler.RequestText());
  }

  [Fact]
  public async Task GetUpdatesAsync_ParsesUpdateIdChatIdAndText()
  {
    var handler = StubTelegramHandler.Ok("""
      [
        {"update_id":10,"message":{"message_id":1,"chat":{"id":777,"type":"private"},"text":"/start abc"}},
        {"update_id":11,"message":{"message_id":2,"chat":{"id":-1001234567890,"type":"group"},"text":"hello"}}
      ]
      """);

    var updates = await CreateClient(handler).GetUpdatesAsync(null, 0);

    Assert.Equal(2, updates.Count);
    Assert.Equal(new TelegramUpdate(10, 777, "/start abc"), updates[0]);
    Assert.Equal(new TelegramUpdate(11, -1001234567890, "hello"), updates[1]);
  }

  [Fact]
  public async Task GetUpdatesAsync_UpdateWithoutMessage_HasNullChatIdAndText()
  {
    var handler = StubTelegramHandler.Ok("[{\"update_id\":12,\"edited_channel_post\":{\"message_id\":5}}]");

    var updates = await CreateClient(handler).GetUpdatesAsync(null, 0);

    var update = Assert.Single(updates);
    Assert.Equal(12, update.UpdateId);
    Assert.Null(update.ChatId);
    Assert.Null(update.Text);
  }

  [Fact]
  public async Task GetUpdatesAsync_MessageWithoutText_HasChatIdAndNullText()
  {
    var handler = StubTelegramHandler.Ok("[{\"update_id\":13,\"message\":{\"message_id\":1,\"chat\":{\"id\":5},\"sticker\":{}}}]");

    var update = Assert.Single(await CreateClient(handler).GetUpdatesAsync(null, 0));

    Assert.Equal(5, update.ChatId);
    Assert.Null(update.Text);
  }

  [Fact]
  public async Task GetUpdatesAsync_EmptyResult_ReturnsEmptyList()
  {
    var handler = StubTelegramHandler.Ok("[]");

    var updates = await CreateClient(handler).GetUpdatesAsync(null, 0);

    Assert.Empty(updates);
  }

  [Fact]
  public async Task SendMessageAsync_PostsJsonToSendMessageWithChatIdTextAndHtmlParseMode()
  {
    var handler = StubTelegramHandler.Ok("{\"message_id\":1}");

    await CreateClient(handler).SendMessageAsync(777, "<b>Hi</b> & bye");

    var request = Assert.Single(handler.Requests);
    Assert.Equal(HttpMethod.Post, request.Method);
    Assert.Equal($"https://api.telegram.org/bot{Token}/sendMessage", request.RequestUri!.AbsoluteUri);
    Assert.Equal("application/json", request.Content!.Headers.ContentType!.MediaType);
    using var json = JsonDocument.Parse(handler.Bodies[0]);
    Assert.Equal(777, json.RootElement.GetProperty("chat_id").GetInt64());
    Assert.Equal("<b>Hi</b> & bye", json.RootElement.GetProperty("text").GetString());
    Assert.Equal("HTML", json.RootElement.GetProperty("parse_mode").GetString());
  }

  [Fact]
  public async Task GetMeAsync_OkFalse_ThrowsTelegramApiException()
  {
    var handler = new StubTelegramHandler(HttpStatusCode.OK, "{\"ok\":false,\"error_code\":401,\"description\":\"Unauthorized\"}");

    await Assert.ThrowsAsync<TelegramApiException>(() => CreateClient(handler).GetMeAsync());
  }

  [Fact]
  public async Task GetUpdatesAsync_OkFalse_ThrowsTelegramApiException()
  {
    var handler = new StubTelegramHandler(HttpStatusCode.OK, "{\"ok\":false,\"description\":\"Conflict\"}");

    await Assert.ThrowsAsync<TelegramApiException>(() => CreateClient(handler).GetUpdatesAsync(null, 0));
  }

  [Fact]
  public async Task SendMessageAsync_OkFalse_ThrowsTelegramApiException()
  {
    var handler = new StubTelegramHandler(HttpStatusCode.OK, "{\"ok\":false,\"description\":\"chat not found\"}");

    await Assert.ThrowsAsync<TelegramApiException>(() => CreateClient(handler).SendMessageAsync(1, "x"));
  }

  [Theory]
  [InlineData(HttpStatusCode.Unauthorized)]
  [InlineData(HttpStatusCode.TooManyRequests)]
  [InlineData(HttpStatusCode.InternalServerError)]
  public async Task SendMessageAsync_NonSuccessStatus_ThrowsTelegramApiException(HttpStatusCode status)
  {
    var handler = new StubTelegramHandler(status, "{\"ok\":false}");

    await Assert.ThrowsAsync<TelegramApiException>(() => CreateClient(handler).SendMessageAsync(1, "x"));
  }

  [Theory]
  [InlineData("not json")]
  [InlineData("")]
  [InlineData("<html>bad gateway</html>")]
  public async Task GetMeAsync_MalformedBody_ThrowsTelegramApiException(string body)
  {
    var handler = new StubTelegramHandler(HttpStatusCode.OK, body);

    await Assert.ThrowsAsync<TelegramApiException>(() => CreateClient(handler).GetMeAsync());
  }

  [Fact]
  public async Task GetUpdatesAsync_MalformedBody_ThrowsTelegramApiException()
  {
    var handler = new StubTelegramHandler(HttpStatusCode.OK, "{\"ok\":true,\"result\":\"nope\"}");

    await Assert.ThrowsAsync<TelegramApiException>(() => CreateClient(handler).GetUpdatesAsync(null, 0));
  }

  [Theory]
  [InlineData(HttpStatusCode.OK, "{\"ok\":false,\"description\":\"Unauthorized\"}")]
  [InlineData(HttpStatusCode.Unauthorized, "{\"ok\":false}")]
  [InlineData(HttpStatusCode.OK, "not json")]
  public async Task Failure_ExceptionMessageNeverContainsBotToken(HttpStatusCode status, string body)
  {
    var handler = new StubTelegramHandler(status, body);

    var exception = await Assert.ThrowsAsync<TelegramApiException>(() => CreateClient(handler).GetMeAsync());

    Assert.DoesNotContain(Token, exception.ToString());
    Assert.DoesNotContain("SECRET-token_value", exception.ToString());
  }

  private static TelegramBotClient CreateClient(HttpMessageHandler handler)
  {
    return new TelegramBotClient(new HttpClient(handler), new TelegramOptions { BotToken = Token });
  }
}
