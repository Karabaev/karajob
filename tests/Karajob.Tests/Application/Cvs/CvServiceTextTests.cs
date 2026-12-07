using Karajob.Application.Cvs;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Cvs;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.Cvs;

public class CvServiceTextTests : CvServiceFixture
{
  [Fact]
  public async Task CreateAsync_RealPdf_StoresExtractedText()
  {
    var details = await Service.CreateAsync(Input(), Upload("cv.pdf", CvFixtureFiles.Pdf("Jane Doe", "Unity Developer")));

    var text = await StoredTextAsync(details.Versions[0].Id);
    Assert.NotNull(text);
    Assert.Contains("Jane Doe", text);
    Assert.Contains("Unity Developer", text);
  }

  [Fact]
  public async Task CreateAsync_UnparsableFile_SucceedsWithNullText()
  {
    var details = await Service.CreateAsync(Input(), Upload("cv.pdf", PdfBytes));

    Assert.Single(details.Versions);
    Assert.Null(await StoredTextAsync(details.Versions[0].Id));
    Assert.Single(Storage.Paths);
  }

  [Fact]
  public async Task AddVersionAsync_Docx_StoresExtractedText()
  {
    var created = await Service.CreateAsync(Input(), Upload());

    var details = await Service.AddVersionAsync(created.Id, Upload("cv.docx", CvFixtureFiles.Docx(["Jane Doe", "Godot Developer"])));

    var text = await StoredTextAsync(details.Versions[0].Id);
    Assert.NotNull(text);
    Assert.Contains("Jane Doe", text);
    Assert.Contains("Godot Developer", text);
  }

  [Fact]
  public async Task AddVersionAsync_UnparsableFile_SucceedsWithNullText()
  {
    var created = await Service.CreateAsync(Input(), Upload());

    var details = await Service.AddVersionAsync(created.Id, Upload("v2.pdf", [0x25, 0x50, 0x44, 0x46, 9, 9]));

    Assert.Equal(2, details.Versions.Count);
    Assert.Null(await StoredTextAsync(details.Versions[0].Id));
  }

  [Fact]
  public async Task GetTextAsync_VersionId_ReturnsThatVersionsText()
  {
    var details = await Service.CreateAsync(Input("Unity CV"), Upload("cv.pdf", CvFixtureFiles.Pdf("Jane Doe")));
    var version = details.Versions[0];

    var result = await Service.GetTextAsync(version.Id);

    Assert.NotNull(result);
    Assert.Equal(details.Id, result.CvDocumentId);
    Assert.Equal("Unity CV", result.CvName);
    Assert.Equal(version.Id, result.CvVersionId);
    Assert.Equal("cv.pdf", result.FileName);
    Assert.Equal(Now, result.CreatedAt);
    Assert.NotNull(result.Text);
    Assert.Contains("Jane Doe", result.Text);
  }

  [Fact]
  public async Task GetTextAsync_VersionWithoutText_ReturnsNullText()
  {
    var details = await Service.CreateAsync(Input(), Upload("cv.pdf", PdfBytes));

    var result = await Service.GetTextAsync(details.Versions[0].Id);

    Assert.NotNull(result);
    Assert.Null(result.Text);
  }

  [Fact]
  public async Task GetTextAsync_OlderVersionId_ReturnsOlderVersion()
  {
    var created = await Service.CreateAsync(Input(), Upload("v1.pdf", CvFixtureFiles.Pdf("First edition")));
    var firstVersionId = created.Versions[0].Id;
    Clock.UtcNow = Now.AddDays(1);
    await Service.AddVersionAsync(created.Id, Upload("v2.pdf", CvFixtureFiles.Pdf("Second edition")));

    var result = await Service.GetTextAsync(firstVersionId);

    Assert.NotNull(result);
    Assert.Equal(firstVersionId, result.CvVersionId);
    Assert.Equal("v1.pdf", result.FileName);
    Assert.Contains("First edition", result.Text);
  }

  [Fact]
  public async Task GetTextAsync_CvDocumentId_ReturnsNewestVersion()
  {
    var created = await Service.CreateAsync(Input(), Upload("v1.pdf", CvFixtureFiles.Pdf("First edition")));
    Clock.UtcNow = Now.AddDays(1);
    var updated = await Service.AddVersionAsync(created.Id, Upload("v2.pdf", CvFixtureFiles.Pdf("Second edition")));

    var result = await Service.GetTextAsync(created.Id);

    Assert.NotNull(result);
    Assert.Equal(created.Id, result.CvDocumentId);
    Assert.Equal(updated.Versions[0].Id, result.CvVersionId);
    Assert.Equal("v2.pdf", result.FileName);
    Assert.Equal(Now.AddDays(1), result.CreatedAt);
    Assert.Contains("Second edition", result.Text);
  }

  [Fact]
  public async Task GetTextAsync_UnknownId_ReturnsNull()
  {
    await Service.CreateAsync(Input(), Upload());

    Assert.Null(await Service.GetTextAsync(Guid.NewGuid()));
  }

  [Fact]
  public async Task GetTextAsync_AnotherUsersVersionId_ReturnsNull()
  {
    var other = await PersistenceFixtures.AddUserAsync(Database);
    var foreign = await ServiceFor(other.Id).CreateAsync(Input(), Upload("cv.pdf", CvFixtureFiles.Pdf("Secret")));

    Assert.Null(await Service.GetTextAsync(foreign.Versions[0].Id));
  }

  [Fact]
  public async Task GetTextAsync_AnotherUsersCvDocumentId_ReturnsNull()
  {
    var other = await PersistenceFixtures.AddUserAsync(Database);
    var foreign = await ServiceFor(other.Id).CreateAsync(Input(), Upload("cv.pdf", CvFixtureFiles.Pdf("Secret")));

    Assert.Null(await Service.GetTextAsync(foreign.Id));
  }

  private async Task<string?> StoredTextAsync(Guid versionId)
  {
    await using var context = Database.CreateContext(SeedData.OwnerId);
    return await context.CvVersions.Where(v => v.Id == versionId).Select(v => v.ExtractedText).SingleAsync();
  }

  [Fact]
  public async Task CreateAsync_ExtractorThrows_DeletesStoredFileAndSavesNothing()
  {
    var failure = new InvalidOperationException("extractor broke");
    var service = TestDbContextFactory.CreateCvService(Database, SeedData.OwnerId, Storage, Clock, Options, new ThrowingExtractor(failure));

    var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(Input(), Upload()));

    Assert.Same(failure, thrown);
    Assert.Empty(Storage.Paths);
    Assert.Equal(0, await CountDocumentsAsync());
  }

  [Fact]
  public async Task AddVersionAsync_ExtractorThrows_DeletesStoredFileAndKeepsOneVersion()
  {
    var created = await Service.CreateAsync(Input(), Upload());
    var failure = new InvalidOperationException("extractor broke");
    var service = TestDbContextFactory.CreateCvService(Database, SeedData.OwnerId, Storage, Clock, Options, new ThrowingExtractor(failure));

    var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => service.AddVersionAsync(created.Id, Upload()));

    Assert.Same(failure, thrown);
    Assert.Single(Storage.Paths);
    Assert.Equal(1, await CountVersionsAsync());
  }

  private class ThrowingExtractor(Exception failure) : ICvTextExtractor
  {
    public string? Extract(Stream content, string contentType)
    {
      throw failure;
    }
  }
}
