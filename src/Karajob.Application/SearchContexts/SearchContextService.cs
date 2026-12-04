using Karajob.Application.Persistence;

namespace Karajob.Application.SearchContexts;

public class SearchContextService(IKarajobDbContextFactory dbContextFactory)
{
  public Task<SearchContext> GetAsync(CancellationToken cancellationToken = default)
  {
    throw new NotImplementedException();
  }
}
