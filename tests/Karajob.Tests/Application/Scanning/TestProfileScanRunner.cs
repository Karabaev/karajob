using Karajob.Application.Notifications;
using Karajob.Application.Resources;
using Karajob.Application.Scanning;
using Karajob.Domain.Scanning;
using Karajob.Infrastructure.Users;
using Karajob.Tests.Application.Notifications;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Karajob.Tests.Application.Scanning;

internal class TestProfileScanRunner(
  SqliteTestDatabase database,
  IEnumerable<IAtsDescriptionReader> readers,
  TimeProvider timeProvider,
  INotifier notifier,
  NotificationOptions notificationOptions,
  IJobPostingPageReader pageReader) : IProfileScanRunner
{
  public static ProfileScanService CreateProfileScanService(
    SqliteTestDatabase database,
    Guid userId,
    IEnumerable<IAtsDescriptionReader> readers,
    TimeProvider timeProvider,
    INotifier notifier,
    NotificationOptions notificationOptions,
    IJobPostingPageReader pageReader)
  {
    return new ProfileScanService(
      new TestDbContextFactory(database, userId),
      new FixedCurrentUser(userId),
      readers,
      pageReader,
      TestDbContextFactory.CreateCompanyUpsertService(database, userId),
      timeProvider,
      notifier,
      notificationOptions,
      TestLocalizer.For<NotificationMessages>(),
      NullLogger<ProfileScanService>.Instance);
  }

  public Task ScanAsync(Guid userId, ScanBatch batch, ScanTrigger trigger, CancellationToken cancellationToken = default)
  {
    return CreateProfileScanService(database, userId, readers, timeProvider, notifier, notificationOptions, pageReader)
      .ApplyAsync(batch, trigger, cancellationToken);
  }
}
