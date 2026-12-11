namespace Karajob.Application.Companies;

public interface ISiteIconReader
{
  /// <summary>Returns null when the page could not be read.</summary>
  Task<SiteIcon?> ReadIconAsync(string pageUrl, CancellationToken cancellationToken = default);
}

/// <summary><paramref name="Url"/> is null when the page declares no icon.</summary>
public record SiteIcon(string? Url);
