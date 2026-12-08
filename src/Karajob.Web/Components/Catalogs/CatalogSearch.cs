using Karajob.Application.Catalogs;

namespace Karajob.Web.Components.Catalogs;

public static class CatalogSearch
{
  public static IReadOnlyList<CatalogListItem> Filter(IReadOnlyList<CatalogListItem> items, string? text)
  {
    var query = text?.Trim();
    if (string.IsNullOrEmpty(query)) return items;

    return items.Where(i => i.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
  }
}
