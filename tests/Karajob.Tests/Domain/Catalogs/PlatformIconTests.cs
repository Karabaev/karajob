using Karajob.Domain.Catalogs;

namespace Karajob.Tests.Domain.Catalogs;

public class PlatformIconTests
{
  [Fact]
  public void SetIconUrl_Url_NormalizesHostToLowercase()
  {
    var entry = new Platform("Sample");

    entry.SetIconUrl("https://CDN.Example.COM/Icons/Sample.svg");

    Assert.Equal("https://cdn.example.com/Icons/Sample.svg", entry.IconUrl);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void SetIconUrl_NullOrBlank_ClearsIcon(string? value)
  {
    var entry = new Platform("Sample");
    entry.SetIconUrl("https://cdn.example.com/a.svg");

    entry.SetIconUrl(value);

    Assert.Null(entry.IconUrl);
  }

  [Theory]
  [InlineData("not a url")]
  [InlineData("ftp://cdn.example.com/a.svg")]
  [InlineData("javascript:alert(1)")]
  public void SetIconUrl_InvalidUrl_ThrowsArgumentException(string value)
  {
    var entry = new Platform("Sample");

    Assert.Throws<ArgumentException>(() => entry.SetIconUrl(value));
  }
}
