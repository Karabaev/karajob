using System.Text.Json;
using Karajob.Web.Vacancies;

namespace Karajob.Tests.Web.Vacancies;

public class BookmarkletMessageTests
{
  private const string Url = "https://example.com/jobs/1";
  private const string Origin = "https://example.com";

  [Fact]
  public void MaxTextLength_Is50000()
  {
    Assert.Equal(50_000, BookmarkletMessage.MaxTextLength);
  }

  [Fact]
  public void Parse_ValidMessage_ReturnsUrlTitleAndText()
  {
    var page = BookmarkletMessage.Parse(Message(Url, "Unity Dev", "We make games."), Origin);

    Assert.Equal(new BookmarkletPage(Url, "Unity Dev", "We make games."), page);
  }

  [Theory]
  [InlineData("null")]
  [InlineData("true")]
  [InlineData("42")]
  [InlineData("\"karajob:page\"")]
  [InlineData("[]")]
  [InlineData("""[{"type":"karajob:page","url":"https://example.com/jobs/1"}]""")]
  public void Parse_DataNotAnObject_ReturnsNull(string json)
  {
    Assert.Null(BookmarkletMessage.Parse(Json(json), Origin));
  }

  [Theory]
  [InlineData("""{"url":"https://example.com/jobs/1"}""")]
  [InlineData("""{"type":null,"url":"https://example.com/jobs/1"}""")]
  [InlineData("""{"type":1,"url":"https://example.com/jobs/1"}""")]
  [InlineData("""{"type":"karajob:ready","url":"https://example.com/jobs/1"}""")]
  [InlineData("""{"type":"KARAJOB:PAGE","url":"https://example.com/jobs/1"}""")]
  public void Parse_MissingOrWrongType_ReturnsNull(string json)
  {
    Assert.Null(BookmarkletMessage.Parse(Json(json), Origin));
  }

  [Theory]
  [InlineData("""{"type":"karajob:page"}""")]
  [InlineData("""{"type":"karajob:page","url":null}""")]
  [InlineData("""{"type":"karajob:page","url":42}""")]
  [InlineData("""{"type":"karajob:page","url":""}""")]
  [InlineData("""{"type":"karajob:page","url":"/jobs/1"}""")]
  [InlineData("""{"type":"karajob:page","url":"example.com/jobs/1"}""")]
  public void Parse_MissingOrNonAbsoluteUrl_ReturnsNull(string json)
  {
    Assert.Null(BookmarkletMessage.Parse(Json(json), Origin));
  }

  [Theory]
  [InlineData("ftp://example.com/jobs/1", "ftp://example.com")]
  [InlineData("javascript:alert(1)", "null")]
  [InlineData("file:///C:/jobs.html", "null")]
  [InlineData("data:text/html,hello", "null")]
  public void Parse_NonHttpUrl_ReturnsNull(string url, string origin)
  {
    Assert.Null(BookmarkletMessage.Parse(Message(url), origin));
  }

  [Theory]
  [InlineData("https://evil.example")]
  [InlineData("http://example.com")]
  [InlineData("https://example.com:8443")]
  [InlineData("https://jobs.example.com")]
  [InlineData("https://example.com.evil.example")]
  [InlineData("https://example.co")]
  [InlineData("null")]
  [InlineData("")]
  public void Parse_OriginDiffersFromUrlOrigin_ReturnsNull(string origin)
  {
    Assert.Null(BookmarkletMessage.Parse(Message(Url), origin));
  }

  [Theory]
  [InlineData("https://example.com:443/jobs/1", "https://example.com")]
  [InlineData("http://example.com:80/jobs/1", "http://example.com")]
  [InlineData("http://example.com/jobs/1", "http://example.com")]
  [InlineData("http://localhost:5000/jobs/1", "http://localhost:5000")]
  [InlineData("https://example.com:8443/jobs/1?id=2#apply", "https://example.com:8443")]
  [InlineData("https://Example.COM/jobs/1", "https://example.com")]
  public void Parse_OriginMatchesUrlOrigin_ReturnsPage(string url, string origin)
  {
    Assert.NotNull(BookmarkletMessage.Parse(Message(url), origin));
  }

  [Fact]
  public void Parse_NonDefaultPortMissingFromOrigin_ReturnsNull()
  {
    Assert.Null(BookmarkletMessage.Parse(Message("http://localhost:5000/jobs/1"), "http://localhost"));
  }

  [Theory]
  [InlineData("\"title\":42")]
  [InlineData("\"title\":{}")]
  [InlineData("\"title\":[\"a\"]")]
  [InlineData("\"text\":42")]
  [InlineData("\"text\":false")]
  [InlineData("\"text\":{}")]
  [InlineData("\"text\":[\"a\"]")]
  public void Parse_TitleOrTextNotAString_ReturnsNull(string property)
  {
    var json = $$"""{"type":"karajob:page","url":"{{Url}}",{{property}}}""";

    Assert.Null(BookmarkletMessage.Parse(Json(json), Origin));
  }

  [Theory]
  [InlineData("\"title\":\"a\\ud83d\"")]
  [InlineData("\"text\":\"a\\ud83d\"")]
  public void Parse_HalfOfSurrogatePair_ReturnsNull(string property)
  {
    var json = $$"""{"type":"karajob:page","url":"{{Url}}",{{property}}}""";

    Assert.Null(BookmarkletMessage.Parse(Json(json), Origin));
  }

  [Fact]
  public void Parse_TitleAndTextAbsent_ReturnsPageWithNulls()
  {
    var page = BookmarkletMessage.Parse(Json($$"""{"type":"karajob:page","url":"{{Url}}"}"""), Origin);

    Assert.Equal(new BookmarkletPage(Url, null, null), page);
  }

  [Fact]
  public void Parse_TitleAndTextNull_ReturnsPageWithNulls()
  {
    var page = BookmarkletMessage.Parse(Message(Url, null, null), Origin);

    Assert.Equal(new BookmarkletPage(Url, null, null), page);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void Parse_BlankTitle_ReturnsNullTitle(string title)
  {
    var page = BookmarkletMessage.Parse(Message(Url, title, "text"), Origin);

    Assert.NotNull(page);
    Assert.Null(page.Title);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(" \n\t\r\n  \n")]
  public void Parse_BlankText_ReturnsNullText(string text)
  {
    var page = BookmarkletMessage.Parse(Message(Url, "Title", text), Origin);

    Assert.NotNull(page);
    Assert.Null(page.Text);
  }

  [Fact]
  public void Parse_TextWithPaddedAndEmptyLines_TrimsDropsEmptyAndSeparatesWithBlankLine()
  {
    var page = BookmarkletMessage.Parse(Message(Url, null, "\n  About us \r\n\r\n\r\n\t We make games.\n   \nJoin us  \n"), Origin);

    Assert.Equal("About us\n\nWe make games.\n\nJoin us", page!.Text);
  }

  [Fact]
  public void Parse_TextOverLimit_CutsToMaxLength()
  {
    var text = new string('a', BookmarkletMessage.MaxTextLength) + "tail";

    var page = BookmarkletMessage.Parse(Message(Url, null, text), Origin);

    Assert.Equal(new string('a', BookmarkletMessage.MaxTextLength), page!.Text);
  }

  [Fact]
  public void Parse_OnlyWhitespaceWithinLimit_CutsBeforeProcessingAndReturnsNullText()
  {
    var text = new string(' ', BookmarkletMessage.MaxTextLength) + "tail";

    var page = BookmarkletMessage.Parse(Message(Url, null, text), Origin);

    Assert.NotNull(page);
    Assert.Null(page.Text);
  }

  [Fact]
  public void Parse_LineSeparatorsGrowTextPastLimit_DoesNotCutAfterJoining()
  {
    var text = string.Concat(Enumerable.Repeat("a\n", BookmarkletMessage.MaxTextLength / 2));

    var page = BookmarkletMessage.Parse(Message(Url, null, text), Origin);

    var expected = string.Join("\n\n", Enumerable.Repeat("a", BookmarkletMessage.MaxTextLength / 2));
    Assert.Equal(expected, page!.Text);
  }

  private static JsonElement Message(string url, string? title = null, string? text = null)
  {
    return JsonSerializer.SerializeToElement(new { type = "karajob:page", url, title, text });
  }

  private static JsonElement Json(string json)
  {
    return JsonSerializer.Deserialize<JsonElement>(json);
  }
}
