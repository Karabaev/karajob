using Karajob.Application.Common;
using Karajob.Application.Companies;
using Karajob.Domain.Companies;

namespace Karajob.Tests.Application.Companies;

public class CompanyServiceAtsBoardTests : CompanyServiceFixture
{
  private static CompanyInput BoardInput(
    string slug = "pixel-forge",
    string name = "Pixel Forge",
    string? careersUrl = null,
    AtsProvider? provider = null,
    string? boardSlug = null)
  {
    return new CompanyInput(slug, name, null, null, [], [], [], careersUrl, provider, boardSlug);
  }

  [Fact]
  public async Task CreateAsync_CareersUrl_IsNormalizedAndSaved()
  {
    var created = await Service.CreateAsync(BoardInput(careersUrl: "https://WWW.PixelForge.example/Careers/"));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal("https://www.pixelforge.example/careers/", created.CareersUrl);
    Assert.Equal("https://www.pixelforge.example/careers/", found!.CareersUrl);
  }

  [Fact]
  public async Task CreateAsync_InvalidCareersUrl_ReportsCareersUrlError()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(BoardInput(careersUrl: "not a url")));

    Assert.Equal(["CareersUrl"], exception.Errors.Keys);
  }

  [Fact]
  public async Task CreateAsync_DetectableCareersUrl_SavesDetectedBoard()
  {
    await Service.CreateAsync(BoardInput(careersUrl: "https://jobs.lever.co/Pixel-Forge/abc"));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(AtsProvider.Lever, found!.AtsProvider);
    Assert.Equal("pixel-forge", found.AtsBoardSlug);
  }

  [Fact]
  public async Task CreateAsync_BlankSlugWithDetectableUrl_SavesDetectedBoard()
  {
    await Service.CreateAsync(BoardInput(careersUrl: "https://boards.greenhouse.io/pixelforge", boardSlug: "  "));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(AtsProvider.Greenhouse, found!.AtsProvider);
    Assert.Equal("pixelforge", found.AtsBoardSlug);
  }

  [Fact]
  public async Task CreateAsync_UndetectableCareersUrl_SavesWithoutBoardAndWithoutError()
  {
    await Service.CreateAsync(BoardInput(careersUrl: "https://pixelforge.example/careers"));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal("https://pixelforge.example/careers", found!.CareersUrl);
    Assert.Null(found.AtsProvider);
    Assert.Null(found.AtsBoardSlug);
  }

  [Fact]
  public async Task CreateAsync_NoCareersUrlAndNoBoard_SavesWithoutBoard()
  {
    var created = await Service.CreateAsync(BoardInput());

    Assert.Null(created.CareersUrl);
    Assert.Null(created.AtsProvider);
    Assert.Null(created.AtsBoardSlug);
  }

  [Fact]
  public async Task CreateAsync_ExplicitBoard_IsSavedWithLowercasedSlug()
  {
    await Service.CreateAsync(BoardInput(provider: AtsProvider.Ashby, boardSlug: " Pixel-Forge "));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(AtsProvider.Ashby, found!.AtsProvider);
    Assert.Equal("pixel-forge", found.AtsBoardSlug);
  }

  [Fact]
  public async Task CreateAsync_ExplicitBoardAndDetectableUrl_ExplicitWins()
  {
    await Service.CreateAsync(BoardInput(
      careersUrl: "https://boards.greenhouse.io/foo",
      provider: AtsProvider.Lever,
      boardSlug: "bar"));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(AtsProvider.Lever, found!.AtsProvider);
    Assert.Equal("bar", found.AtsBoardSlug);
  }

  [Fact]
  public async Task CreateAsync_ProviderWithoutSlug_ReportsAtsBoardSlugError()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(BoardInput(provider: AtsProvider.Lever)));

    Assert.Equal(["AtsBoardSlug"], exception.Errors.Keys);
  }

  [Fact]
  public async Task CreateAsync_SlugWithoutProvider_ReportsAtsBoardSlugError()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(BoardInput(boardSlug: "pixel-forge")));

    Assert.Equal(["AtsBoardSlug"], exception.Errors.Keys);
  }

  [Fact]
  public async Task CreateAsync_InvalidBoardSlug_ReportsAtsBoardSlugErrorAndSavesNothing()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(BoardInput(provider: AtsProvider.Lever, boardSlug: "a b")));

    Assert.Equal(["AtsBoardSlug"], exception.Errors.Keys);
    Assert.Empty(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task CreateAsync_BoardUsedByAnotherCompany_ReportsAtsBoardSlugError()
  {
    await Service.CreateAsync(BoardInput(provider: AtsProvider.Lever, boardSlug: "shared"));

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(BoardInput(slug: "other", name: "Other", provider: AtsProvider.Lever, boardSlug: "Shared")));

    Assert.Equal(["AtsBoardSlug"], exception.Errors.Keys);
  }

  [Fact]
  public async Task CreateAsync_DetectedBoardUsedByAnotherCompany_ReportsAtsBoardSlugError()
  {
    await Service.CreateAsync(BoardInput(provider: AtsProvider.Lever, boardSlug: "shared"));

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(BoardInput(slug: "other", name: "Other", careersUrl: "https://jobs.lever.co/shared")));

    Assert.Equal(["AtsBoardSlug"], exception.Errors.Keys);
  }

  [Fact]
  public async Task CreateAsync_SameSlugOnDifferentProviders_Succeeds()
  {
    await Service.CreateAsync(BoardInput(provider: AtsProvider.Lever, boardSlug: "shared"));

    var other = await Service.CreateAsync(BoardInput(slug: "other", name: "Other", provider: AtsProvider.Ashby, boardSlug: "shared"));

    Assert.Equal(AtsProvider.Ashby, other.AtsProvider);
  }

  [Fact]
  public async Task UpdateAsync_ResavingOwnBoard_DoesNotConflictWithItself()
  {
    var created = await Service.CreateAsync(BoardInput(provider: AtsProvider.Lever, boardSlug: "mine"));

    var updated = await Service.UpdateAsync(created.Id, BoardInput(name: "Renamed", provider: AtsProvider.Lever, boardSlug: "mine"));

    Assert.Equal(AtsProvider.Lever, updated.AtsProvider);
    Assert.Equal("mine", updated.AtsBoardSlug);
  }

  [Fact]
  public async Task UpdateAsync_BoardUsedByAnotherCompany_ReportsAtsBoardSlugError()
  {
    await Service.CreateAsync(BoardInput(slug: "taken", name: "Taken", provider: AtsProvider.Lever, boardSlug: "shared"));
    var created = await Service.CreateAsync(BoardInput());

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateAsync(created.Id, BoardInput(provider: AtsProvider.Lever, boardSlug: "shared")));

    Assert.Equal(["AtsBoardSlug"], exception.Errors.Keys);
  }

  [Fact]
  public async Task UpdateAsync_DetectableCareersUrl_SavesDetectedBoard()
  {
    var created = await Service.CreateAsync(BoardInput());

    await Service.UpdateAsync(created.Id, BoardInput(careersUrl: "https://apply.workable.com/pixel-forge/"));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(AtsProvider.Workable, found!.AtsProvider);
    Assert.Equal("pixel-forge", found.AtsBoardSlug);
  }

  [Fact]
  public async Task UpdateAsync_NoBoardAndNoCareersUrl_ClearsBoard()
  {
    var created = await Service.CreateAsync(BoardInput(provider: AtsProvider.Lever, boardSlug: "mine"));

    await Service.UpdateAsync(created.Id, BoardInput());

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Null(found!.AtsProvider);
    Assert.Null(found.AtsBoardSlug);
    Assert.Null(found.CareersUrl);
  }

  [Fact]
  public async Task UpdateAsync_ExplicitBoardOverridesDetectedBoard()
  {
    var created = await Service.CreateAsync(BoardInput(careersUrl: "https://jobs.lever.co/foo"));

    await Service.UpdateAsync(created.Id, BoardInput(
      careersUrl: "https://jobs.lever.co/foo",
      provider: AtsProvider.Ashby,
      boardSlug: "bar"));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(AtsProvider.Ashby, found!.AtsProvider);
    Assert.Equal("bar", found.AtsBoardSlug);
  }

  [Fact]
  public async Task UpdateAsync_InvalidCareersUrl_ReportsCareersUrlError()
  {
    var created = await Service.CreateAsync(BoardInput());

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateAsync(created.Id, BoardInput(careersUrl: "ftp://example.com")));

    Assert.Equal(["CareersUrl"], exception.Errors.Keys);
  }

  [Fact]
  public async Task SearchAsync_CompanyWithBoard_ItemCarriesProvider()
  {
    await Service.CreateAsync(BoardInput(provider: AtsProvider.SmartRecruiters, boardSlug: "pixel"));

    var item = Assert.Single(await Service.SearchAsync(null));

    Assert.Equal(AtsProvider.SmartRecruiters, item.AtsProvider);
  }

  [Fact]
  public async Task SearchAsync_CompanyWithoutBoard_ItemProviderIsNull()
  {
    await Service.CreateAsync(BoardInput());

    var item = Assert.Single(await Service.SearchAsync(null));

    Assert.Null(item.AtsProvider);
  }
}
