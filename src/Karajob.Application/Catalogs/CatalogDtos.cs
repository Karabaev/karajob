namespace Karajob.Application.Catalogs;

public record CatalogListItem(
  Guid Id, string Name, string? Code, string? TimeZoneId = null, IReadOnlyList<Guid>? ParentIds = null, string? IconUrl = null,
  string? Group = null);

public record CatalogInput(string Name, string? Code = null, string? IconUrl = null);
