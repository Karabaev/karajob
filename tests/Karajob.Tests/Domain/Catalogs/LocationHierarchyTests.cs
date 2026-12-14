using Karajob.Domain.Catalogs;

namespace Karajob.Tests.Domain.Catalogs;

// Europe > EU > Germany, Croatia
// Europe > Balkans > Croatia, Serbia > Belgrade
// USA stands alone.
public class LocationHierarchyTests
{
  private readonly Location europe = new("Europe");
  private readonly Location eu = new("EU");
  private readonly Location balkans = new("Balkans");
  private readonly Location germany = new("Germany");
  private readonly Location croatia = new("Croatia");
  private readonly Location serbia = new("Serbia");
  private readonly Location belgrade = new("Belgrade");
  private readonly Location usa = new("USA");

  [Fact]
  public void DescendantsOf_TopLocation_ReturnsAllLevelsWithoutItself()
  {
    var found = Build().DescendantsOf(europe.Id);

    AssertSet(found, eu, balkans, germany, croatia, serbia, belgrade);
  }

  [Fact]
  public void DescendantsOf_MiddleLocation_ReturnsOnlyWhatIsBelowIt()
  {
    var found = Build().DescendantsOf(balkans.Id);

    AssertSet(found, croatia, serbia, belgrade);
  }

  [Fact]
  public void DescendantsOf_Leaf_ReturnsEmpty()
  {
    Assert.Empty(Build().DescendantsOf(belgrade.Id));
  }

  [Fact]
  public void DescendantsOf_UnknownId_ReturnsEmpty()
  {
    Assert.Empty(Build().DescendantsOf(Guid.NewGuid()));
  }

  [Fact]
  public void AncestorsOf_DeepLocation_ReturnsAllLevelsWithoutItself()
  {
    var found = Build().AncestorsOf(belgrade.Id);

    AssertSet(found, serbia, balkans, europe);
  }

  [Fact]
  public void AncestorsOf_SeveralParentsSharingAnAncestor_ReturnsAllOfThem()
  {
    var found = Build().AncestorsOf(croatia.Id);

    AssertSet(found, eu, balkans, europe);
  }

  [Fact]
  public void AncestorsOf_TopLocation_ReturnsEmpty()
  {
    Assert.Empty(Build().AncestorsOf(europe.Id));
  }

  [Fact]
  public void AncestorsOf_UnknownId_ReturnsEmpty()
  {
    Assert.Empty(Build().AncestorsOf(Guid.NewGuid()));
  }

  [Fact]
  public void FittingFor_EmptyInput_ReturnsEmpty()
  {
    Assert.Empty(Build().FittingFor([]));
  }

  [Fact]
  public void FittingFor_DeepLocation_ReturnsItAndItsAncestorsWithoutTheirOtherChildren()
  {
    var found = Build().FittingFor([belgrade.Id]);

    AssertSet(found, belgrade, serbia, balkans, europe);
  }

  [Fact]
  public void FittingFor_TopLocation_ReturnsItAndAllDescendants()
  {
    var found = Build().FittingFor([europe.Id]);

    AssertSet(found, europe, eu, balkans, germany, croatia, serbia, belgrade);
  }

  [Fact]
  public void FittingFor_MiddleLocation_ReturnsBothDirectionsWithoutSiblings()
  {
    var found = Build().FittingFor([serbia.Id]);

    AssertSet(found, serbia, belgrade, balkans, europe);
  }

  [Fact]
  public void FittingFor_DescendantWithSecondParent_DoesNotIncludeThatParent()
  {
    var found = Build().FittingFor([eu.Id]);

    AssertSet(found, eu, germany, croatia, europe);
  }

  [Fact]
  public void FittingFor_LocationWithSeveralParents_IncludesEveryBranchUpwards()
  {
    var found = Build().FittingFor([croatia.Id]);

    AssertSet(found, croatia, eu, balkans, europe);
  }

  [Fact]
  public void FittingFor_SeveralIds_ReturnsTheUnion()
  {
    var found = Build().FittingFor([serbia.Id, germany.Id]);

    AssertSet(found, serbia, belgrade, balkans, germany, eu, europe);
  }

  [Fact]
  public void FittingFor_IdWithoutLinks_ReturnsOnlyIt()
  {
    var found = Build().FittingFor([usa.Id]);

    AssertSet(found, usa);
  }

  private static void AssertSet(IReadOnlySet<Guid> found, params Location[] expected)
  {
    Assert.Equal(expected.Select(l => l.Id).Order(), found.Order());
  }

  private LocationHierarchy Build()
  {
    eu.SetParents([europe.Id]);
    balkans.SetParents([europe.Id]);
    germany.SetParents([eu.Id]);
    croatia.SetParents([eu.Id, balkans.Id]);
    serbia.SetParents([balkans.Id]);
    belgrade.SetParents([serbia.Id]);
    Location[] locations = [europe, eu, balkans, germany, croatia, serbia, belgrade, usa];
    return new LocationHierarchy(locations.SelectMany(l => l.Parents));
  }
}
