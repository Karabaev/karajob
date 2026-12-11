using Karajob.Web.Components.Shared;

namespace Karajob.Tests.Web.Components.Shared;

public class WebLinkTests
{
  [Theory]
  [InlineData("https://example.com/jobs/1", "https://example.com/jobs/1")]
  [InlineData("http://example.com/jobs/1", "http://example.com/jobs/1")]
  [InlineData("  https://example.com/jobs/1  ", "https://example.com/jobs/1")]
  [InlineData("https://example.com", "https://example.com/")]
  public void Openable_HttpOrHttpsUrl_ReturnsAbsoluteUri(string url, string expected)
  {
    Assert.Equal(expected, WebLink.Openable(url));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("not a url")]
  [InlineData("javascript:alert(1)")]
  [InlineData("ftp://x.com")]
  [InlineData("/relative/path")]
  public void Openable_NotOpenable_ReturnsNull(string? url)
  {
    Assert.Null(WebLink.Openable(url));
  }
}
