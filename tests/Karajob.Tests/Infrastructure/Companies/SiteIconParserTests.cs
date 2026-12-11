using Karajob.Infrastructure.Companies;

namespace Karajob.Tests.Infrastructure.Companies;

public class SiteIconParserTests
{
  private static readonly Uri PageUri = new("https://www.example.com/en/about");

  [Fact]
  public void Parse_SingleQuotedHrefBeforeRel_ReturnsIcon()
  {
    const string html = "<link href='https://www.madheadgames.com/wp-content/themes/mhg/favicon.ico' rel='icon' />";

    Assert.Equal("https://www.madheadgames.com/wp-content/themes/mhg/favicon.ico", SiteIconParser.Parse(html, PageUri));
  }

  [Fact]
  public void Parse_DoubleQuotedRelBeforeHref_ReturnsIcon()
  {
    const string html = "<html><head><link rel=\"icon\" type=\"image/png\" href=\"https://cdn.example.com/icon.png\"></head></html>";

    Assert.Equal("https://cdn.example.com/icon.png", SiteIconParser.Parse(html, PageUri));
  }

  [Fact]
  public void Parse_ShortcutIcon_ReturnsIcon()
  {
    const string html = "<link rel=\"shortcut icon\" href=\"https://cdn.example.com/shortcut.ico\">";

    Assert.Equal("https://cdn.example.com/shortcut.ico", SiteIconParser.Parse(html, PageUri));
  }

  [Theory]
  [InlineData("<LINK REL=\"ICON\" HREF=\"https://cdn.example.com/Icon.png\">")]
  [InlineData("<Link Rel=\"Shortcut Icon\" Href=\"https://cdn.example.com/Icon.png\">")]
  public void Parse_TagAndRelInAnyCase_ReturnsIconWithPathCasePreserved(string html)
  {
    Assert.Equal("https://cdn.example.com/Icon.png", SiteIconParser.Parse(html, PageUri));
  }

  [Fact]
  public void Parse_TagSplitOverSeveralLines_ReturnsIcon()
  {
    const string html = "<link\n  rel=\"icon\"\n  sizes=\"32x32\"\n  href=\"https://cdn.example.com/icon.png\"\n/>";

    Assert.Equal("https://cdn.example.com/icon.png", SiteIconParser.Parse(html, PageUri));
  }

  [Fact]
  public void Parse_AppleTouchIconBeforeIcon_PrefersIcon()
  {
    const string html = """
      <link rel="apple-touch-icon" href="https://cdn.example.com/apple.png">
      <link rel="icon" href="https://cdn.example.com/icon.png">
      """;

    Assert.Equal("https://cdn.example.com/icon.png", SiteIconParser.Parse(html, PageUri));
  }

  [Fact]
  public void Parse_OnlyAppleTouchIcon_ReturnsIt()
  {
    const string html = "<link rel=\"apple-touch-icon\" sizes=\"180x180\" href=\"https://cdn.example.com/apple.png\">";

    Assert.Equal("https://cdn.example.com/apple.png", SiteIconParser.Parse(html, PageUri));
  }

  [Theory]
  [InlineData("")]
  [InlineData("<html><head><title>No icon</title></head></html>")]
  [InlineData("<link rel=\"stylesheet\" href=\"/site.css\">")]
  [InlineData("<link rel=\"mask-icon\" href=\"/mask.svg\" color=\"#000000\">")]
  [InlineData("<link rel=\"icon\">")]
  [InlineData("<a rel=\"icon\" href=\"/icon.png\">icon</a>")]
  public void Parse_NoDeclaredIcon_ReturnsNull(string html)
  {
    Assert.Null(SiteIconParser.Parse(html, PageUri));
  }

  [Fact]
  public void Parse_MaskIconBeforeIcon_ReturnsIcon()
  {
    const string html = """
      <link rel="mask-icon" href="https://cdn.example.com/mask.svg">
      <link rel="icon" href="https://cdn.example.com/icon.png">
      """;

    Assert.Equal("https://cdn.example.com/icon.png", SiteIconParser.Parse(html, PageUri));
  }

  [Theory]
  [InlineData("/static/icon.png", "https://www.example.com/static/icon.png")]
  [InlineData("icon.png", "https://www.example.com/en/icon.png")]
  [InlineData("../icon.png", "https://www.example.com/icon.png")]
  [InlineData("//cdn.example.net/icon.png", "https://cdn.example.net/icon.png")]
  public void Parse_RelativeHref_ResolvesAgainstPageUri(string href, string expected)
  {
    var html = $"<link rel=\"icon\" href=\"{href}\">";

    Assert.Equal(expected, SiteIconParser.Parse(html, PageUri));
  }

  [Fact]
  public void Parse_HtmlEntitiesInHref_DecodesThem()
  {
    const string html = "<link rel=\"icon\" href=\"https://cdn.example.com/icon.png?w=32&amp;h=32\">";

    Assert.Equal("https://cdn.example.com/icon.png?w=32&h=32", SiteIconParser.Parse(html, PageUri));
  }

  [Theory]
  [InlineData("data:image/png;base64,iVBORw0KGgo=")]
  [InlineData("data:,")]
  [InlineData("javascript:void(0)")]
  [InlineData("ftp://example.com/icon.png")]
  public void Parse_OnlyNonHttpHref_ReturnsNull(string href)
  {
    var html = $"<link rel=\"icon\" href=\"{href}\">";

    Assert.Null(SiteIconParser.Parse(html, PageUri));
  }

  [Fact]
  public void Parse_OverlongHref_SkipsIt()
  {
    var html = $"""
      <link rel="icon" href="https://cdn.example.com/icon.png?q={new string('a', 2048)}">
      <link rel="apple-touch-icon" href="https://cdn.example.com/apple.png">
      """;

    Assert.Equal("https://cdn.example.com/apple.png", SiteIconParser.Parse(html, PageUri));
  }

  [Fact]
  public void Parse_DataIconBeforeHttpIcon_ReturnsHttpIcon()
  {
    const string html = """
      <link rel="icon" href="data:image/png;base64,iVBORw0KGgo=">
      <link rel="icon" href="https://cdn.example.com/icon.png">
      """;

    Assert.Equal("https://cdn.example.com/icon.png", SiteIconParser.Parse(html, PageUri));
  }

  [Fact]
  public void Parse_DataIconAndAppleTouchIcon_ReturnsAppleTouchIcon()
  {
    const string html = """
      <link rel="icon" href="data:image/png;base64,iVBORw0KGgo=">
      <link rel="apple-touch-icon" href="https://cdn.example.com/apple.png">
      """;

    Assert.Equal("https://cdn.example.com/apple.png", SiteIconParser.Parse(html, PageUri));
  }
}
