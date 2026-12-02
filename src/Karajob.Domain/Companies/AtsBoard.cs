using Karajob.Domain.Normalization;

namespace Karajob.Domain.Companies;

public record AtsBoard
{
  private static readonly Dictionary<string, AtsProvider> Hosts = new(StringComparer.OrdinalIgnoreCase)
  {
    ["boards.greenhouse.io"] = AtsProvider.Greenhouse,
    ["boards.eu.greenhouse.io"] = AtsProvider.Greenhouse,
    ["job-boards.greenhouse.io"] = AtsProvider.Greenhouse,
    ["job-boards.eu.greenhouse.io"] = AtsProvider.Greenhouse,
    ["jobs.lever.co"] = AtsProvider.Lever,
    ["jobs.eu.lever.co"] = AtsProvider.Lever,
    ["jobs.ashbyhq.com"] = AtsProvider.Ashby,
    ["apply.workable.com"] = AtsProvider.Workable,
    ["careers.smartrecruiters.com"] = AtsProvider.SmartRecruiters,
    ["jobs.smartrecruiters.com"] = AtsProvider.SmartRecruiters,
  };

  // Hosts whose boards are served only by the provider's EU API. Greenhouse EU boards are served by the global API.
  private static readonly HashSet<string> EuHosts = new(StringComparer.OrdinalIgnoreCase) { "jobs.eu.lever.co" };

  // Job links on these hosts start with a fixed segment instead of the board slug.
  private static readonly Dictionary<AtsProvider, HashSet<string>> ReservedSegments = new()
  {
    [AtsProvider.Workable] = new(StringComparer.OrdinalIgnoreCase) { "j" },
    [AtsProvider.SmartRecruiters] = new(StringComparer.OrdinalIgnoreCase) { "oneclick-ui" },
  };

  public AtsProvider Provider { get; }
  public string Slug { get; }
  public AtsRegion Region { get; }

  public static bool SupportsEu(AtsProvider provider)
  {
    return provider == AtsProvider.Lever;
  }

  public static AtsBoard? Detect(string? url)
  {
    if (string.IsNullOrWhiteSpace(url)) return null;

    var text = url.Trim();
    if (!text.Contains("://", StringComparison.Ordinal))
    {
      text = "https://" + text;
    }

    if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return null;

    var host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
    if (!Hosts.TryGetValue(host, out var provider)) return null;

    var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
    var slug = provider == AtsProvider.Greenhouse && segments is ["embed", ..]
      ? QueryValue(uri, "for")
      : segments.FirstOrDefault();
    if (slug is null) return null;
    if (ReservedSegments.TryGetValue(provider, out var reserved) && reserved.Contains(slug)) return null;

    try
    {
      return new AtsBoard(provider, Uri.UnescapeDataString(slug), EuHosts.Contains(host) ? AtsRegion.Eu : AtsRegion.Global);
    }
    catch (ArgumentException)
    {
      return null;
    }
  }

  private static string? QueryValue(Uri uri, string name)
  {
    return uri.Query.TrimStart('?')
      .Split('&', StringSplitOptions.RemoveEmptyEntries)
      .Select(p => p.Split('=', 2))
      .Where(p => p.Length == 2 && p[0].Equals(name, StringComparison.OrdinalIgnoreCase))
      .Select(p => p[1])
      .FirstOrDefault();
  }

  public AtsBoard(AtsProvider provider, string slug, AtsRegion region = AtsRegion.Global)
  {
    if (!Enum.IsDefined(provider)) throw new ArgumentOutOfRangeException(nameof(provider), provider, "Unknown ATS provider.");
    if (!Enum.IsDefined(region)) throw new ArgumentOutOfRangeException(nameof(region), region, "Unknown ATS region.");
    if (region == AtsRegion.Eu && !SupportsEu(provider)) throw new ArgumentException($"{provider} has no EU region.", nameof(region));

    Provider = provider;
    Slug = Normalize.AtsBoardSlug(slug);
    Region = region;
  }
}
