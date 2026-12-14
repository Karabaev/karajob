using Karajob.Domain.Common;
using Karajob.Domain.Normalization;

namespace Karajob.Domain.Catalogs;

public class Location(string name) : CatalogEntry(name)
{
  private readonly List<LocationParent> parents = [];

  public string? TimeZoneId { get; private set; }
  public IReadOnlyCollection<LocationParent> Parents => parents;

  public void SetParents(IEnumerable<Guid> parentIds)
  {
    var wanted = parentIds.Select(id => Require.NotEmpty(id, nameof(parentIds))).Distinct().ToList();
    if (wanted.Contains(Id))
    {
      throw new ArgumentException("A location cannot be its own parent.", nameof(parentIds));
    }

    parents.RemoveAll(p => !wanted.Contains(p.ParentId));
    foreach (var parentId in wanted.Where(id => parents.All(p => p.ParentId != id)))
    {
      parents.Add(new LocationParent(Id, parentId));
    }
  }

  public string? CountryCode { get; private set; }

  public void SetCountryCode(string? countryCode)
  {
    CountryCode = string.IsNullOrWhiteSpace(countryCode) ? null : Normalize.CountryCode(countryCode);
  }

  public void SetTimeZone(string? timeZoneId)
  {
    TimeZoneId = string.IsNullOrWhiteSpace(timeZoneId) ? null : UserTime.NormalizeId(timeZoneId);
  }
}
