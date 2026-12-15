using Karajob.Domain.Normalization;

namespace Karajob.Domain.Catalogs;

public class Platform(string name) : CatalogEntry(name)
{
  public string? IconUrl { get; private set; }

  public void SetIconUrl(string? iconUrl)
  {
    IconUrl = string.IsNullOrWhiteSpace(iconUrl) ? null : Normalize.WebUrl(iconUrl);
  }
}
