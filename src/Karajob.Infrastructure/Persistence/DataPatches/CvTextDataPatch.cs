using Karajob.Application.Cvs;
using Karajob.Application.Files;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Persistence.DataPatches;

public class CvTextDataPatch(IFileStorage fileStorage, ICvTextExtractor extractor, ILogger<CvTextDataPatch> logger) : IDataPatch
{
  public int Number => 1;
  public string Name => "Extract CV text";

  public async Task ApplyAsync(KarajobDbContext context, CancellationToken cancellationToken)
  {
    var versions = await context.CvVersions
      .IgnoreQueryFilters()
      .Where(v => v.ExtractedText == null)
      .ToListAsync(cancellationToken);

    var filled = 0;
    var withoutText = 0;
    var missingFiles = 0;
    foreach (var version in versions)
    {
      try
      {
        using var stream = fileStorage.OpenRead(version.StoragePath);
        version.ExtractedText = extractor.Extract(stream, version.ContentType);
      }
      catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
      {
        logger.LogWarning("CV version {VersionId} file '{StoragePath}' is missing, text left empty", version.Id, version.StoragePath);
        missingFiles++;
        continue;
      }

      if (version.ExtractedText is null)
      {
        withoutText++;
        continue;
      }

      filled++;
    }

    await context.SaveChangesAsync(cancellationToken);
    logger.LogInformation(
      "CV text extraction: {Filled} filled, {WithoutText} without text, {MissingFiles} missing files",
      filled,
      withoutText,
      missingFiles);
  }
}
