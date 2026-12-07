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
    var unreadableFiles = 0;
    foreach (var version in versions)
    {
      try
      {
        using var stream = fileStorage.OpenRead(version.StoragePath);
        version.ExtractedText = extractor.Extract(stream, version.ContentType);
      }
      catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
      {
        logger.LogWarning(exception, "CV version {VersionId} file '{StoragePath}' could not be read, text left empty", version.Id, version.StoragePath);
        unreadableFiles++;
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
      "CV text extraction: {Filled} filled, {WithoutText} without text, {UnreadableFiles} unreadable files",
      filled,
      withoutText,
      unreadableFiles);
  }
}
