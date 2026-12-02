using Karajob.Application.Persistence;
using Karajob.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.JobBoards;

public class JobBoardService(IKarajobDbContextFactory dbContextFactory, IStringLocalizer<JobBoardMessages> localizer)
{
  public Task<IReadOnlyList<JobBoardListItem>> ListAsync(string? query, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  public Task<JobBoardListItem?> FindAsync(Guid id, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  public Task<JobBoardListItem> CreateAsync(JobBoardInput input, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  public Task<JobBoardListItem> UpdateAsync(Guid id, JobBoardInput input, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }

  public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
