using Karajob.Domain.Normalization;

namespace Karajob.Tests.Domain.Normalization;

public class NormalizeCountryCodeTests
{
  [Theory]
  [InlineData("rs", "rs")]
  [InlineData("RS", "rs")]
  [InlineData("Us", "us")]
  [InlineData("  ME  ", "me")]
  public void CountryCode_TwoLatinLetters_ReturnsTrimmedLowercase(string value, string expected)
  {
    Assert.Equal(expected, Normalize.CountryCode(value));
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("r")]
  [InlineData("srb")]
  [InlineData("r1")]
  [InlineData("r-")]
  [InlineData("r s")]
  [InlineData("\u0440\u0441")]
  public void CountryCode_NotTwoLatinLetters_ThrowsArgumentException(string value)
  {
    Assert.ThrowsAny<ArgumentException>(() => Normalize.CountryCode(value));
  }
}
