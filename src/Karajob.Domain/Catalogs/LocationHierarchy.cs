namespace Karajob.Domain.Catalogs;

public class LocationHierarchy
{
  private readonly ILookup<Guid, Guid> parents;
  private readonly ILookup<Guid, Guid> children;

  public IReadOnlySet<Guid> DescendantsOf(Guid id)
  {
    return Reachable(id, children);
  }

  public IReadOnlySet<Guid> AncestorsOf(Guid id)
  {
    return Reachable(id, parents);
  }

  // A location fits when it is one of the ids, inside one of them or contains one of them.
  public IReadOnlySet<Guid> FittingFor(IEnumerable<Guid> ids)
  {
    var fitting = new HashSet<Guid>();
    foreach (var id in ids)
    {
      fitting.Add(id);
      fitting.UnionWith(DescendantsOf(id));
      fitting.UnionWith(AncestorsOf(id));
    }

    return fitting;
  }

  private static HashSet<Guid> Reachable(Guid start, ILookup<Guid, Guid> links)
  {
    var found = new HashSet<Guid>();
    var pending = new Stack<Guid>([start]);
    while (pending.TryPop(out var current))
    {
      foreach (var next in links[current].Where(found.Add))
      {
        pending.Push(next);
      }
    }

    found.Remove(start);
    return found;
  }

  public LocationHierarchy(IEnumerable<LocationParent> links)
  {
    var all = links.ToList();
    parents = all.ToLookup(l => l.LocationId, l => l.ParentId);
    children = all.ToLookup(l => l.ParentId, l => l.LocationId);
  }
}
