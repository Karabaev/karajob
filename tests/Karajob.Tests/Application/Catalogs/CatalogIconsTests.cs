using Karajob.Application.Catalogs;

namespace Karajob.Tests.Application.Catalogs;

public class CatalogIconsTests
{
  [Theory]
  [InlineData("rs", "https://flagcdn.com/rs.svg")]
  [InlineData("US", "https://flagcdn.com/us.svg")]
  public void CountryFlag_Code_ReturnsLowercaseFlagCdnSvg(string code, string expected)
  {
    Assert.Equal(expected, CatalogIcons.CountryFlag(code));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void CountryFlag_NullOrBlank_ReturnsNull(string? code)
  {
    Assert.Null(CatalogIcons.CountryFlag(code));
  }

  [Theory]
  [InlineData("en", "gb")]
  [InlineData("ru", "ru")]
  [InlineData("uk", "ua")]
  [InlineData("de", "de")]
  [InlineData("fr", "fr")]
  [InlineData("es", "es")]
  [InlineData("pt", "pt")]
  [InlineData("it", "it")]
  [InlineData("pl", "pl")]
  [InlineData("ja", "jp")]
  [InlineData("zh", "cn")]
  [InlineData("ko", "kr")]
  [InlineData("tr", "tr")]
  public void LanguageFlag_KnownCode_ReturnsMappedFlag(string code, string country)
  {
    Assert.Equal($"https://flagcdn.com/{country}.svg", CatalogIcons.LanguageFlag(code));
  }

  [Theory]
  [InlineData("EN")]
  [InlineData("En")]
  public void LanguageFlag_UpperCaseCode_IsCaseInsensitive(string code)
  {
    Assert.Equal("https://flagcdn.com/gb.svg", CatalogIcons.LanguageFlag(code));
  }

  [Theory]
  [InlineData("xx")]
  [InlineData("sr")]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("  ")]
  public void LanguageFlag_UnmappedOrBlank_ReturnsNull(string? code)
  {
    Assert.Null(CatalogIcons.LanguageFlag(code));
  }

  [Theory]
  [InlineData(CatalogKind.Engine, "Unity", "unity")]
  [InlineData(CatalogKind.Engine, "Unreal Engine", "unrealengine")]
  [InlineData(CatalogKind.Engine, "Godot", "godotengine")]
  [InlineData(CatalogKind.Platform, "macOS", "apple")]
  [InlineData(CatalogKind.Platform, "iOS", "ios")]
  [InlineData(CatalogKind.Platform, "Android", "android")]
  [InlineData(CatalogKind.Platform, "Linux", "linux")]
  [InlineData(CatalogKind.Platform, "PlayStation", "playstation")]
  [InlineData(CatalogKind.Platform, "Steam", "steam")]
  public void Default_WellKnownName_ReturnsSimpleIconsUrl(CatalogKind kind, string name, string slug)
  {
    Assert.Equal($"https://cdn.simpleicons.org/{slug}", CatalogIcons.Default(kind, name));
  }

  [Theory]
  [InlineData("  UNITY ")]
  [InlineData("unity")]
  public void Default_NameWithCaseAndWhitespace_IsCaseInsensitiveAndTrimmed(string name)
  {
    Assert.Equal("https://cdn.simpleicons.org/unity", CatalogIcons.Default(CatalogKind.Engine, name));
  }

  [Theory]
  [InlineData("PC")]
  [InlineData("Windows")]
  public void Default_Windows_ReturnsDeviconUrl(string name)
  {
    Assert.Equal(
      "https://cdn.jsdelivr.net/gh/devicons/devicon/icons/windows11/windows11-original.svg",
      CatalogIcons.Default(CatalogKind.Platform, name));
  }

  [Theory]
  [InlineData("Xbox")]
  [InlineData("Nintendo Switch")]
  public void Default_NamesWithoutACdnIcon_ReturnNull(string name)
  {
    Assert.Null(CatalogIcons.Default(CatalogKind.Platform, name));
  }

  [Fact]
  public void Default_UnknownName_ReturnsNull()
  {
    Assert.Null(CatalogIcons.Default(CatalogKind.Engine, "Phaser"));
  }

  [Theory]
  [InlineData(CatalogKind.Role)]
  [InlineData(CatalogKind.Location)]
  [InlineData(CatalogKind.Language)]
  [InlineData(CatalogKind.Currency)]
  public void Default_OtherKinds_ReturnsNull(CatalogKind kind)
  {
    Assert.Null(CatalogIcons.Default(kind, "Unity"));
  }
}
