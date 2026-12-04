using Karajob.Application.Persistence;
using Karajob.Application.Users;
using Karajob.Domain.Scanning;

namespace Karajob.Application.Scanning;

// Scoped to one profile: ICurrentUser and the DbContext user filter must belong to the profile being scanned.
public class ProfileScanService(
  IKarajobDbContextFactory dbContextFactory,
  ICurrentUser currentUser,
  IEnumerable<IAtsDescriptionReader> descriptionReaders,
  TimeProvider timeProvider)
{
  public const int LogRetention = 50;

  public Task ApplyAsync(ScanBatch batch, ScanTrigger trigger, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
