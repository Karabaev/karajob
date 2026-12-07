using Karajob.Application.Cvs;
using Karajob.Domain.Cvs;
using Karajob.Infrastructure.Cvs;
using Karajob.Infrastructure.Persistence;
using Karajob.Infrastructure.Persistence.DataPatches;
using Karajob.Tests.Application.Cvs;
using Karajob.Tests.Infrastructure.Cvs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Karajob.Tests.Infrastructure.Persistence;

public class CvTextDataPatchTests : IAsyncLifetime
{
  private readonly InMemoryFileStorage storage = new();
  private SqliteTestDatabase database = null!;
  private Guid secondUserId;

  public async Task InitializeAsync()
  {
    database = await SqliteTestDatabase.CreateAsync();
    secondUserId = (await PersistenceFixtures.AddUserAsync(database)).Id;
  }

  public async Task DisposeAsync()
  {
    await database.DisposeAsync();
  }

  [Fact]
  public void Identity_Always_IsPatchNumberOneNamedExtractCvText()
  {
    var patch = CreatePatch();

    Assert.Equal(1, patch.Number);
    Assert.Equal("Extract CV text", patch.Name);
  }

  [Fact]
  public async Task ApplyAsync_VersionsOfTwoUsers_StoresTextForBoth()
  {
    var owner = await AddVersionAsync(SeedData.OwnerId, "owner.pdf", CvFixtureFiles.Pdf("Owner resume"));
    var second = await AddVersionAsync(secondUserId, "second.pdf", CvFixtureFiles.Pdf("Second resume"));

    await ApplyAsync();

    Assert.Contains("Owner resume", await TextOfAsync(owner));
    Assert.Contains("Second resume", await TextOfAsync(second));
  }

  [Fact]
  public async Task ApplyAsync_DocxVersion_StoresText()
  {
    var version = await AddVersionAsync(
      SeedData.OwnerId,
      "cv.docx",
      CvFixtureFiles.Docx(["Docx resume"]),
      CvContentTypes.Docx);

    await ApplyAsync();

    Assert.Contains("Docx resume", await TextOfAsync(version));
  }

  [Fact]
  public async Task ApplyAsync_FileIsMissing_LeavesTextNullAndStillProcessesOthers()
  {
    var missing = await AddVersionAsync(SeedData.OwnerId, "missing.pdf", null);
    var present = await AddVersionAsync(secondUserId, "present.pdf", CvFixtureFiles.Pdf("Present resume"));

    await ApplyAsync();

    Assert.Null(await TextOfAsync(missing));
    Assert.Contains("Present resume", await TextOfAsync(present));
  }

  [Fact]
  public async Task ApplyAsync_VersionAlreadyHasText_LeavesItUntouched()
  {
    var version = await AddVersionAsync(
      SeedData.OwnerId,
      "cv.pdf",
      CvFixtureFiles.Pdf("Different file content"),
      extractedText: "Existing text");

    await ApplyAsync();

    Assert.Equal("Existing text", await TextOfAsync(version));
  }

  [Fact]
  public async Task ApplyAsync_FileWithoutText_LeavesTextNull()
  {
    var version = await AddVersionAsync(SeedData.OwnerId, "blank.pdf", CvFixtureFiles.Pdf());

    await ApplyAsync();

    Assert.Null(await TextOfAsync(version));
  }

  private CvTextDataPatch CreatePatch()
  {
    return new CvTextDataPatch(
      storage,
      new CvTextExtractor(NullLogger<CvTextExtractor>.Instance),
      NullLogger<CvTextDataPatch>.Instance);
  }

  private async Task ApplyAsync()
  {
    await using var context = database.CreateContext(SeedData.OwnerId);
    await CreatePatch().ApplyAsync(context, CancellationToken.None);
  }

  private async Task<Guid> AddVersionAsync(
    Guid userId,
    string fileName,
    byte[]? content,
    string contentType = CvContentTypes.Pdf,
    string? extractedText = null)
  {
    var path = $"cv/{userId:N}/{Guid.NewGuid():N}-{fileName}";
    if (content is not null)
    {
      await storage.SaveAsync(path, new MemoryStream(content));
    }

    var document = new CvDocument(userId, $"CV {fileName}", SeedData.EnglishLanguageId, PersistenceFixtures.Moment);
    var version = document.AddVersion(fileName, path, contentType, content?.Length ?? 1, null, PersistenceFixtures.Moment, extractedText);
    await using var context = database.CreateContext(userId);
    context.CvDocuments.Add(document);
    await context.SaveChangesAsync();
    return version.Id;
  }

  private async Task<string?> TextOfAsync(Guid versionId)
  {
    await using var context = database.CreateContext(SeedData.OwnerId);
    return await context.CvVersions.IgnoreQueryFilters()
      .Where(v => v.Id == versionId)
      .Select(v => v.ExtractedText)
      .SingleAsync();
  }
}
