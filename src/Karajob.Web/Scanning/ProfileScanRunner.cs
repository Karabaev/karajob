using Karajob.Application.Scanning;
using Karajob.Domain.Scanning;
using Karajob.Web.Users;

namespace Karajob.Web.Scanning;

// A scan has no HTTP request or circuit, so each profile gets its own DI scope whose ICurrentUser is that profile.
public class ProfileScanRunner(IServiceScopeFactory scopeFactory) : IProfileScanRunner
{
  public async Task ScanAsync(Guid userId, ScanBatch batch, ScanTrigger trigger, CancellationToken cancellationToken = default)
  {
    await using var scope = scopeFactory.CreateAsyncScope();
    scope.ServiceProvider.GetRequiredService<ProfileCurrentUser>().SetUserId(userId);
    await scope.ServiceProvider.GetRequiredService<ProfileScanService>().ApplyAsync(batch, trigger, cancellationToken);
  }
}
