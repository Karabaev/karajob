using System.Security.Claims;
using Karajob.Application.Users;
using Karajob.Domain.Common;

namespace Karajob.Web.Users;

public class ProfileCurrentUser : ICurrentUser
{
  private Guid? _userId;

  public Guid UserId => _userId ?? throw new InvalidOperationException("No profile selected.");
  public TimeZoneInfo TimeZone { get; private set; } = TimeZoneInfo.Utc;

  public void SetUser(ClaimsPrincipal user)
  {
    _userId = ProfileAuthentication.GetUserId(user);
  }

  public void SetUserId(Guid userId)
  {
    _userId = Require.NotEmpty(userId);
  }

  public void SetTimeZone(TimeZoneInfo timeZone)
  {
    TimeZone = timeZone;
  }

  public event Action? ProfileUpdated;

  public void NotifyProfileUpdated(UserDto profile)
  {
    SetTimeZone(UserTime.Find(profile.TimeZoneId));
    ProfileUpdated?.Invoke();
  }

  public bool IsCurrent(Guid userId)
  {
    return _userId == userId;
  }
}
