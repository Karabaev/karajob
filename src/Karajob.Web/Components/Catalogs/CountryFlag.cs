namespace Karajob.Web.Components.Catalogs;

public static class CountryFlag
{
  public static string? Url(string? countryCode)
  {
    return string.IsNullOrWhiteSpace(countryCode) ? null : $"https://flagcdn.com/{countryCode.ToLowerInvariant()}.svg";
  }
}
