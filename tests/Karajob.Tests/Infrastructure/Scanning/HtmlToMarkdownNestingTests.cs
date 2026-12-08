using Karajob.Infrastructure.Scanning;

namespace Karajob.Tests.Infrastructure.Scanning;

public class HtmlToMarkdownNestingTests
{
  // The converter recurses per nesting level, and a stack overflow cannot be caught: it ends the process.
  [Theory]
  [InlineData(1_000)]
  [InlineData(50_000)]
  public void Convert_DeeplyNestedHtml_KeepsTheTextWithoutOverflowing(int depth)
  {
    var html = string.Concat(Enumerable.Repeat("<div>", depth)) + "Unity &amp; C#";

    Assert.Equal("Unity & C#", HtmlToMarkdown.Convert(html));
  }

  [Fact]
  public void Convert_ManySiblingElements_AreStillConverted()
  {
    var html = "<ul>" + string.Concat(Enumerable.Repeat("<li><b>item</b></li>", 500)) + "</ul>";

    Assert.Contains("- **item**", HtmlToMarkdown.Convert(html));
  }
}
