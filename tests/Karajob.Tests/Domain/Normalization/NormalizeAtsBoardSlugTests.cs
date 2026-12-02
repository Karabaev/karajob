using Karajob.Domain.Normalization;

namespace Karajob.Tests.Domain.Normalization;

public class NormalizeAtsBoardSlugTests
{
  [Theory]
  [InlineData(" Remedy ", "remedy")]
  [InlineData("remedy-games", "remedy-games")]
  [InlineData("remedy_games", "remedy_games")]
  [InlineData("remedy.games", "remedy.games")]
  [InlineData("4A-Games", "4a-games")]
  [InlineData("0xdev", "0xdev")]
  public void AtsBoardSlug_ValidInput_ReturnsNormalized(string input, string expected)
  {
    Assert.Equal(expected, Normalize.AtsBoardSlug(input));
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("a b")]
  [InlineData("-remedy")]
  [InlineData(".remedy")]
  [InlineData("_remedy")]
  [InlineData("rem/edy")]
  [InlineData("rem!edy")]
  [InlineData("ремеди")]
  public void AtsBoardSlug_InvalidInput_Throws(string input)
  {
    Assert.ThrowsAny<ArgumentException>(() => Normalize.AtsBoardSlug(input));
  }

  [Fact]
  public void AtsBoardSlug_Null_Throws()
  {
    Assert.ThrowsAny<ArgumentException>(() => Normalize.AtsBoardSlug(null!));
  }
}
