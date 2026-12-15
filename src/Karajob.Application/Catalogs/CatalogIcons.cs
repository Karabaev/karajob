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
    ["PC"] = "windows",
    ["Windows"] = "windows",
    ["macOS"] = "apple",
    ["iOS"] = "ios",
    ["Android"] = "android",
    ["Linux"] = "linux",
    ["PlayStation"] = "playstation",
    ["Xbox"] = "xbox",
    ["Nintendo Switch"] = "nintendoswitch",
    ["Steam"] = "steam",
  };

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

    return SimpleIconSlugs.TryGetValue(name.Trim(), out var slug) ? $"https://cdn.simpleicons.org/{slug}" : null;
  }
}
