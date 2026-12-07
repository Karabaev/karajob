using Karajob.Application.Cvs;
using Karajob.Application.Files;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Persistence.DataPatches;

public class CvTextDataPatch(IFileStorage fileStorage, ICvTextExtractor extractor, ILogger<CvTextDataPatch> logger) : IDataPatch
{
  public int Number => 1;
  public string Name => "Extract CV text";

  public Task ApplyAsync(KarajobDbContext context, CancellationToken cancellationToken)
  {
    throw new NotImplementedException();
  }
}
