using Karajob.Domain.Common;

namespace Karajob.Domain.Catalogs;

public class Location(string name) : CatalogEntry(name)
{
  private readonly List<LocationParent> parents = [];

  public string? TimeZoneId { get; private set; }
  public IReadOnlyCollection<LocationParent> Parents => parents;

  public void SetParents(IEnumerable<Guid> parentIds)
  {
    throw new NotImplementedException();
  }

  public void SetTimeZone(string? timeZoneId)
  {
    TimeZoneId = string.IsNullOrWhiteSpace(timeZoneId) ? null : UserTime.NormalizeId(timeZoneId);
  }
}
