using Karajob.Web.Components.Catalogs;

namespace Karajob.Tests.Web.Components.Catalogs;

public class CountryFlagTests
{
  [Theory]
  [InlineData("rs", "https://flagcdn.com/rs.svg")]
  [InlineData("US", "https://flagcdn.com/us.svg")]
  public void Url_Code_ReturnsLowercaseFlagCdnSvg(string code, string expected)
  {
    Assert.Equal(expected, CountryFlag.Url(code));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Url_NullOrBlank_ReturnsNull(string? code)
  {
    Assert.Null(CountryFlag.Url(code));
  }
}
