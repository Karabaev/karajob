using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Karajob.Domain.Normalization;

public static partial class Normalize
{
  private static readonly HashSet<string> TrackingParams = new(StringComparer.OrdinalIgnoreCase)
  {
    "gclid", "fbclid", "yclid", "msclkid", "igshid", "_ga", "_gl", "mc_cid", "mc_eid",
    "ref", "refid", "trk", "trkinfo", "trackingid", "lipi", "alternatechannel", "ebp",
    "gh_src", "lever-origin", "lever-source",
    "hhtmfrom", "hhtmsource",
  };

  private static readonly Dictionary<char, string> CyrillicMap = new()
  {
    ['а'] = "a", ['б'] = "b", ['в'] = "v", ['г'] = "g", ['д'] = "d", ['е'] = "e", ['ё'] = "e",
    ['ж'] = "zh", ['з'] = "z", ['и'] = "i", ['й'] = "y", ['к'] = "k", ['л'] = "l", ['м'] = "m",
    ['н'] = "n", ['о'] = "o", ['п'] = "p", ['р'] = "r", ['с'] = "s", ['т'] = "t", ['у'] = "u",
    ['ф'] = "f", ['х'] = "kh", ['ц'] = "ts", ['ч'] = "ch", ['ш'] = "sh", ['щ'] = "shch",
    ['ъ'] = "", ['ы'] = "y", ['ь'] = "", ['э'] = "e", ['ю'] = "yu", ['я'] = "ya",
  };

  public static string Slug(string value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
    var slug = value.Trim().ToLowerInvariant();
    if (!SlugPattern().IsMatch(slug)) throw new ArgumentException($"'{value}' is not a valid slug.", paramName);
    return slug;
  }

  public static string Slugify(string value)
  {
    var builder = new StringBuilder();
    var pendingSeparator = false;
    foreach (var ch in Transliterate(value.ToLowerInvariant()).Normalize(NormalizationForm.FormD))
    {
      if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
      {
        continue;
      }

      if (ch is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
      {
        if (pendingSeparator && builder.Length > 0)
        {
          builder.Append('-');
        }

        pendingSeparator = false;
        builder.Append(ch);
      }
      else
      {
        pendingSeparator = true;
      }
    }

    return builder.ToString();
  }

  public static string Domain(string value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
    var host = value.Trim();
    var schemeEnd = host.IndexOf("://", StringComparison.Ordinal);
    if (schemeEnd >= 0)
    {
      host = host[(schemeEnd + 3)..];
    }

    var hostEnd = host.IndexOfAny(['/', '?', '#']);
    if (hostEnd >= 0)
    {
      host = host[..hostEnd];
    }

    var portStart = host.LastIndexOf(':');
    if (portStart >= 0)
    {
      host = host[..portStart];
    }

    host = StripWww(host.TrimEnd('.').ToLowerInvariant());
    if (!host.Contains('.') || Uri.CheckHostName(host) != UriHostNameType.Dns)
    {
      throw new ArgumentException($"'{value}' is not a valid domain.", paramName);
    }

    return host;
  }

  public static string Alias(string value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
    return WhitespacePattern().Replace(value.Trim(), " ").ToLowerInvariant();
  }

  public static string LanguageCode(string value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
    var code = value.Trim().ToLowerInvariant();
    if (!LanguageCodePattern().IsMatch(code)) throw new ArgumentException($"'{value}' is not a valid language code.", paramName);
    return code;
  }

  public static string CurrencyCode(string value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
    var code = value.Trim().ToUpperInvariant();
    if (!CurrencyCodePattern().IsMatch(code)) throw new ArgumentException($"'{value}' is not a valid currency code.", paramName);
    return code;
  }

  public static string CountryCode(string value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
    var code = value.Trim().ToLowerInvariant();
    if (!CountryCodePattern().IsMatch(code)) throw new ArgumentException($"'{value}' is not a valid country code.", paramName);
    return code;
  }

  public static string HexColor(string value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
    var color = value.Trim().ToLowerInvariant();
    if (!HexColorPattern().IsMatch(color)) throw new ArgumentException($"'{value}' is not a #rrggbb color.", paramName);
    return color;
  }

  public static string AtsBoardSlug(string value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
    var slug = value.Trim().ToLowerInvariant();
    if (!AtsBoardSlugPattern().IsMatch(slug)) throw new ArgumentException($"'{value}' is not a valid ATS board slug.", paramName);
    return slug;
  }

  public static string WebUrl(string value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
  {
    ParseHttpUrl(value, paramName);
    var trimmed = value.Trim();
    var authorityStart = trimmed.IndexOf("://", StringComparison.Ordinal) + 3;
    var authorityEnd = trimmed.IndexOfAny(['/', '?', '#'], authorityStart);
    if (authorityEnd < 0)
    {
      return trimmed.ToLowerInvariant();
    }

    return trimmed[..authorityEnd].ToLowerInvariant() + trimmed[authorityEnd..];
  }

  public static string LinkedInUrl(string value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
  {
    var host = ParseHttpUrl(value, paramName).Host;
    if (host != "linkedin.com" && !host.EndsWith(".linkedin.com", StringComparison.Ordinal))
    {
      throw new ArgumentException($"'{value}' is not a LinkedIn URL.", paramName);
    }

    return WebUrl(value, paramName);
  }

  public static string VacancyUrl(string value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
  {
    var uri = ParseHttpUrl(value, paramName);
    var result = new StringBuilder("https://").Append(StripWww(uri.Host.ToLowerInvariant()));
    // The scheme is forced to https, so an explicit :443 on an http URL is the default port too.
    if (!uri.IsDefaultPort && uri.Port != 443)
    {
      result.Append(':').Append(uri.Port);
    }

    result.Append(uri.AbsolutePath.TrimEnd('/'));

    var kept = uri.Query.TrimStart('?')
      .Split('&', StringSplitOptions.RemoveEmptyEntries)
      .Where(p => !IsTrackingParam(ParamName(p)))
      .ToList();
    if (kept.Count > 0)
    {
      result.Append('?').Append(string.Join('&', kept));
    }

    // Hash-routed career sites keep the job id in the fragment; plain anchors like #apply are noise.
    if (uri.Fragment.StartsWith("#/", StringComparison.Ordinal) || uri.Fragment.StartsWith("#!", StringComparison.Ordinal))
    {
      result.Append(uri.Fragment);
    }

    return result.ToString();
  }

  // Browsers submit textarea text with LF, while a Windows checkout compiles string literals with CRLF.
  public static string LineEndings(string value)
  {
    return value.ReplaceLineEndings("\n");
  }

  private static string Transliterate(string value)
  {
    var builder = new StringBuilder(value.Length);
    foreach (var ch in value)
    {
      builder.Append(CyrillicMap.TryGetValue(ch, out var latin) ? latin : ch.ToString());
    }

    return builder.ToString();
  }

  private static Uri ParseHttpUrl(string value, string? paramName)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
    if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
    {
      throw new ArgumentException($"'{value}' is not an absolute http(s) URL.", paramName);
    }

    return uri;
  }

  private static string StripWww(string host)
  {
    return host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
  }

  private static string ParamName(string param)
  {
    var separator = param.IndexOf('=');
    return separator < 0 ? param : param[..separator];
  }

  private static bool IsTrackingParam(string name)
  {
    return name.StartsWith("utm_", StringComparison.OrdinalIgnoreCase) || TrackingParams.Contains(name);
  }

  [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
  private static partial Regex SlugPattern();

  [GeneratedRegex("^[a-z0-9][a-z0-9._-]*$")]
  private static partial Regex AtsBoardSlugPattern();

  [GeneratedRegex("^[a-z]{2,3}$")]
  private static partial Regex LanguageCodePattern();

  [GeneratedRegex("^[a-z]{2}$")]
  private static partial Regex CountryCodePattern();

  [GeneratedRegex("^[A-Z]{3}$")]
  private static partial Regex CurrencyCodePattern();

  [GeneratedRegex("^#[0-9a-f]{6}$")]
  private static partial Regex HexColorPattern();

  [GeneratedRegex(@"\s+")]
  private static partial Regex WhitespacePattern();
}
