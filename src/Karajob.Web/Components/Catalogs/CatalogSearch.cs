using Karajob.Application.Catalogs;

namespace Karajob.Web.Components.Catalogs;

public static class CatalogSearch
{
  public static IReadOnlyList<CatalogListItem> Filter(IReadOnlyList<CatalogListItem> items, string? text)
  {
    var query = text?.Trim();
    // A focused field searches by the selected name, which must not narrow the list to that one item.
    if (string.IsNullOrEmpty(query) || items.Any(i => string.Equals(i.Name, query, StringComparison.Ordinal))) return items;

    return items.Where(i => i.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
  }
}
