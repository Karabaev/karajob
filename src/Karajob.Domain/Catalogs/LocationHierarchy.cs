namespace Karajob.Domain.Catalogs;

public class LocationHierarchy
{
  public IReadOnlySet<Guid> DescendantsOf(Guid id)
  {
    throw new NotImplementedException();
  }

  public IReadOnlySet<Guid> AncestorsOf(Guid id)
  {
    throw new NotImplementedException();
  }

  public IReadOnlySet<Guid> FittingFor(IEnumerable<Guid> ids)
  {
    throw new NotImplementedException();
  }

  public LocationHierarchy(IEnumerable<LocationParent> links)
  {
  }
}
