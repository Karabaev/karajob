using Karajob.Domain.Common;

namespace Karajob.Domain.Tracks;

public class TrackRole : IUserOwned
{
  public Guid Id { get; private set; }
  public Guid UserId { get; private set; }
  public Guid TrackId { get; private set; }
  public Guid RoleId { get; private set; }

  internal TrackRole(Guid userId, Guid trackId, Guid roleId)
  {
    Id = Guid.CreateVersion7();
    UserId = Require.NotEmpty(userId);
    TrackId = Require.NotEmpty(trackId);
    RoleId = Require.NotEmpty(roleId);
  }
}
