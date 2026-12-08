using Karajob.Application.Tracks;
using Karajob.Domain.Tracks;

namespace Karajob.Tests.Application.Tracks;

public class TrackListItemTests
{
  private static readonly Guid Primary = Guid.NewGuid();
  private static readonly Guid Additional = Guid.NewGuid();

  [Fact]
  public void HasRole_PrimaryRole_ReturnsTrue()
  {
    Assert.True(Item().HasRole(Primary));
  }

  [Fact]
  public void HasRole_AdditionalRole_ReturnsTrue()
  {
    Assert.True(Item().HasRole(Additional));
  }

  [Fact]
  public void HasRole_UnrelatedRole_ReturnsFalse()
  {
    Assert.False(Item().HasRole(Guid.NewGuid()));
  }

  private static TrackListItem Item()
  {
    return new TrackListItem(Guid.NewGuid(), "Name", Primary, "Role", WorkFormat.Remote, "en", TrackStatus.Active, [], [Additional]);
  }
}
