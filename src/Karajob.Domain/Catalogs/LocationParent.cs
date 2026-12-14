using Karajob.Domain.Common;

namespace Karajob.Domain.Catalogs;

public class LocationParent
{
  public Guid Id { get; private set; }
  public Guid LocationId { get; private set; }
  public Guid ParentId { get; private set; }

  internal LocationParent(Guid locationId, Guid parentId)
  {
    Id = Guid.CreateVersion7();
    LocationId = Require.NotEmpty(locationId);
    ParentId = Require.NotEmpty(parentId);
  }
}
