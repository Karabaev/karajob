using Karajob.Application.Scanning;
using Karajob.Domain.Scanning;
using Karajob.Infrastructure.Users;
using Karajob.Tests.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Scanning;

internal class TestProfileScanRunner(SqliteTestDatabase database, IEnumerable<IAtsDescriptionReader> readers, TimeProvider timeProvider) : IProfileScanRunner
{
  public static ProfileScanService CreateProfileScanService(
    SqliteTestDatabase database,
    Guid userId,
    IEnumerable<IAtsDescriptionReader> readers,
    TimeProvider timeProvider)
  {
    return new ProfileScanService(new TestDbContextFactory(database, userId), new FixedCurrentUser(userId), readers, timeProvider);
  }

  public Task ScanAsync(Guid userId, ScanBatch batch, ScanTrigger trigger, CancellationToken cancellationToken = default)
  {
    return CreateProfileScanService(database, userId, readers, timeProvider).ApplyAsync(batch, trigger, cancellationToken);
  }
}
