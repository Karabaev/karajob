using Karajob.Infrastructure.Scanning;

namespace Karajob.Tests.Infrastructure.Scanning;

public class HtmlToMarkdownTests
{
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Convert_NullOrBlank_ReturnsNull(string? html)
  {
    Assert.Null(HtmlToMarkdown.Convert(html));
  }

  [Fact]
  public void Convert_StrongInsideParagraph_BecomesBold()
  {
    Assert.Equal("Hello **world**", HtmlToMarkdown.Convert("<p>Hello <strong>world</strong></p>"));
  }

  [Fact]
  public void Convert_UnorderedList_BecomesDashItems()
  {
    var markdown = HtmlToMarkdown.Convert("<ul><li>a</li><li>b</li></ul>");

    var lines = markdown!.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
    Assert.Contains("- a", lines);
    Assert.Contains("- b", lines);
  }

  [Fact]
  public void Convert_Heading_BecomesHashPrefixedLine()
  {
    Assert.Equal("### Title", HtmlToMarkdown.Convert("<h3>Title</h3>"));
  }

  [Fact]
  public void Convert_HtmlEntity_IsDecoded()
  {
    Assert.Equal("Tom & Jerry", HtmlToMarkdown.Convert("Tom &amp; Jerry"));
  }

  [Fact]
  public void Convert_UnknownInlineTag_IsDroppedAndTextKept()
  {
    var markdown = HtmlToMarkdown.Convert("<span style=\"x\">kept</span>");

    Assert.Equal("kept", markdown);
    Assert.DoesNotContain("<span", markdown);
  }

  [Fact]
  public void Convert_HtmlComment_IsRemoved()
  {
    var markdown = HtmlToMarkdown.Convert("<p>before<!-- hidden note -->after</p>");

    Assert.DoesNotContain("hidden note", markdown);
    Assert.DoesNotContain("<!--", markdown);
    Assert.Contains("before", markdown);
    Assert.Contains("after", markdown);
  }

  [Fact]
  public void Convert_SurroundingWhitespace_IsTrimmed()
  {
    var markdown = HtmlToMarkdown.Convert("\n  <p>text</p>\n\n  ");

    Assert.Equal("text", markdown);
  }
}
