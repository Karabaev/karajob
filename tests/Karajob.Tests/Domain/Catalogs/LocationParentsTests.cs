using Karajob.Domain.Catalogs;

namespace Karajob.Tests.Domain.Catalogs;

public class LocationParentsTests
{
  [Fact]
  public void Ctor_NewLocation_HasNoParents()
  {
    var location = new Location("Serbia");

    Assert.Empty(location.Parents);
  }

  [Fact]
  public void SetParents_NewIds_CreatesOneLinkPerParent()
  {
    var location = new Location("Serbia");
    Guid[] parentIds = [Guid.NewGuid(), Guid.NewGuid()];

    location.SetParents(parentIds);

    Assert.Equal(parentIds.Order(), location.Parents.Select(p => p.ParentId).Order());
    Assert.All(location.Parents, p => Assert.Equal(location.Id, p.LocationId));
    Assert.All(location.Parents, p => Assert.NotEqual(Guid.Empty, p.Id));
    Assert.Equal(2, location.Parents.Select(p => p.Id).Distinct().Count());
  }

  [Fact]
  public void SetParents_DuplicateIds_CollapsesThem()
  {
    var location = new Location("Serbia");
    var parentId = Guid.NewGuid();

    location.SetParents([parentId, parentId]);

    Assert.Equal(parentId, Assert.Single(location.Parents).ParentId);
  }

  [Fact]
  public void SetParents_OtherIds_ReplacesPreviousParents()
  {
    var location = new Location("Serbia");
    location.SetParents([Guid.NewGuid()]);
    var replacement = Guid.NewGuid();

    location.SetParents([replacement]);

    Assert.Equal(replacement, Assert.Single(location.Parents).ParentId);
  }

  [Fact]
  public void SetParents_IdAlreadyLinked_KeepsTheSameLinkInstanceAndId()
  {
    var location = new Location("Serbia");
    var kept = Guid.NewGuid();
    location.SetParents([kept, Guid.NewGuid()]);
    var link = location.Parents.Single(p => p.ParentId == kept);
    var linkId = link.Id;

    location.SetParents([Guid.NewGuid(), kept]);

    var after = location.Parents.Single(p => p.ParentId == kept);
    Assert.Same(link, after);
    Assert.Equal(linkId, after.Id);
    Assert.Equal(2, location.Parents.Count);
  }

  [Fact]
  public void SetParents_EmptyList_ClearsParents()
  {
    var location = new Location("Serbia");
    location.SetParents([Guid.NewGuid(), Guid.NewGuid()]);

    location.SetParents([]);

    Assert.Empty(location.Parents);
  }

  [Fact]
  public void SetParents_EmptyGuid_ThrowsArgumentException()
  {
    var location = new Location("Serbia");

    Assert.ThrowsAny<ArgumentException>(() => location.SetParents([Guid.Empty]));
  }

  [Fact]
  public void SetParents_OwnId_ThrowsArgumentException()
  {
    var location = new Location("Serbia");

    Assert.ThrowsAny<ArgumentException>(() => location.SetParents([location.Id]));
  }

  [Fact]
  public void SetParents_RejectedList_KeepsPreviousParents()
  {
    var location = new Location("Serbia");
    var previous = Guid.NewGuid();
    location.SetParents([previous]);

    Assert.ThrowsAny<ArgumentException>(() => location.SetParents([Guid.NewGuid(), location.Id]));

    Assert.Equal(previous, Assert.Single(location.Parents).ParentId);
  }
}
