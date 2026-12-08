using Karajob.Domain.Common;
using Karajob.Domain.Companies;

namespace Karajob.Domain.Scanning;

public class ScanRunError : IUserOwned
{
  public Guid Id { get; private set; }
  public Guid UserId { get; private set; }
  public Guid ScanRunId { get; private set; }
  public string CompanyName { get; private set; }
  public AtsProvider? Provider { get; private set; }
  public string Message { get; private set; }

  internal ScanRunError(Guid userId, Guid scanRunId, string companyName, AtsProvider? provider, string message)
  {
    Id = Guid.CreateVersion7();
    UserId = Require.NotEmpty(userId);
    ScanRunId = Require.NotEmpty(scanRunId);
    CompanyName = Require.NotBlank(companyName);
    Provider = provider;
    Message = Require.NotBlank(message);
  }

  private ScanRunError()
  {
    CompanyName = null!;
    Message = null!;
  }
}
