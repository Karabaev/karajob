namespace Karajob.Application.Catalogs;

public static class CatalogIcons
{
  private static readonly Dictionary<string, string> LanguageCountries = new(StringComparer.OrdinalIgnoreCase)
  {
    ["en"] = "gb",
    ["ru"] = "ru",
    ["uk"] = "ua",
    ["de"] = "de",
    ["fr"] = "fr",
    ["es"] = "es",
    ["pt"] = "pt",
    ["it"] = "it",
    ["pl"] = "pl",
    ["ja"] = "jp",
    ["zh"] = "cn",
    ["ko"] = "kr",
    ["tr"] = "tr",
  };

  private static readonly Dictionary<string, string> SimpleIconSlugs = new(StringComparer.OrdinalIgnoreCase)
  {
    ["Unity"] = "unity",
    ["Unreal Engine"] = "unrealengine",
    ["Godot"] = "godotengine",
    ["macOS"] = "apple",
    ["iOS"] = "ios",
    ["Android"] = "android",
    ["Linux"] = "linux",
    ["PlayStation"] = "playstation",
    ["Steam"] = "steam",
  };

  private const string WindowsIcon = "https://cdn.jsdelivr.net/gh/devicons/devicon/icons/windows11/windows11-original.svg";

  public static string? CountryFlag(string? countryCode)
  {
    return string.IsNullOrWhiteSpace(countryCode) ? null : $"https://flagcdn.com/{countryCode.Trim().ToLowerInvariant()}.svg";
  }

  public static string? LanguageFlag(string? languageCode)
  {
    return languageCode is not null && LanguageCountries.TryGetValue(languageCode.Trim(), out var country) ? CountryFlag(country) : null;
  }

  public static string? Default(CatalogKind kind, string name)
  {
    if (kind is not (CatalogKind.Engine or CatalogKind.Platform)) return null;

    var trimmed = name.Trim();
    if (trimmed.Equals("PC", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("Windows", StringComparison.OrdinalIgnoreCase)) return WindowsIcon;

    return SimpleIconSlugs.TryGetValue(trimmed, out var slug) ? $"https://cdn.simpleicons.org/{slug}" : null;
  }
}
