using Karajob.Application.Common;
using Karajob.Application.Companies;
using Karajob.Domain.Companies;

namespace Karajob.Tests.Application.Companies;

public class CompanyServiceNeedsReviewTests : CompanyServiceFixture
{
  private static CompanyInput CareersInput(string slug = "pixel-forge", string name = "Pixel Forge", string? careersUrl = null)
  {
    return new CompanyInput(slug, name, null, null, [], [], [], careersUrl);
  }

  [Fact]
  public async Task CreateAsync_NeedsReviewTrue_StoresFlag()
  {
    var created = await Service.CreateAsync(Input(), needsReview: true);

    Assert.True(created.NeedsReview);
    Assert.True((await Service.FindBySlugAsync("pixel-forge"))!.NeedsReview);
  }

  [Fact]
  public async Task CreateAsync_NeedsReviewFalse_StoresNoFlag()
  {
    var created = await Service.CreateAsync(Input(), needsReview: false);

    Assert.False(created.NeedsReview);
    Assert.False((await Service.FindBySlugAsync("pixel-forge"))!.NeedsReview);
  }

  [Fact]
  public async Task CreateAsync_WithoutFlagArgument_DoesNotNeedReview()
  {
    var created = await Service.CreateAsync(Input());

    Assert.False(created.NeedsReview);
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task UpdateAsync_WithoutFlagArgument_KeepsNeedsReview(bool needsReview)
  {
    var created = await Service.CreateAsync(Input(), needsReview);

    var updated = await Service.UpdateAsync(created.Id, Input(name: "Pixel Forge Studio"));

    Assert.Equal(needsReview, updated.NeedsReview);
    Assert.Equal(needsReview, (await Service.FindBySlugAsync("pixel-forge"))!.NeedsReview);
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task UpdateAsync_WithFlagArgument_SetsNeedsReview(bool needsReview)
  {
    var created = await Service.CreateAsync(Input(), !needsReview);

    var updated = await Service.UpdateAsync(created.Id, Input(), needsReview);

    Assert.Equal(needsReview, updated.NeedsReview);
    Assert.Equal(needsReview, (await Service.FindBySlugAsync("pixel-forge"))!.NeedsReview);
  }

  [Fact]
  public async Task MarkReviewedAsync_FlaggedCompany_ClearsFlagAndReturnsDetails()
  {
    var created = await Service.CreateAsync(Input(), needsReview: true);

    var reviewed = await Service.MarkReviewedAsync(created.Id);

    Assert.Equal(created.Id, reviewed.Id);
    Assert.False(reviewed.NeedsReview);
    Assert.False((await Service.FindBySlugAsync("pixel-forge"))!.NeedsReview);
  }

  [Fact]
  public async Task MarkReviewedAsync_FlaggedCompany_ChangesNothingElse()
  {
    var created = await Service.CreateAsync(
      Input(website: "https://pixelforge.example", description: "About", domains: ["pixelforge.example"], aliases: ["forge"]),
      needsReview: true);
    await Service.SaveNoteAsync(created.Id, "note", true);
    var before = (await Service.FindBySlugAsync("pixel-forge"))!;
    IconReader.RequestedUrls.Clear();

    await Service.MarkReviewedAsync(created.Id);

    var after = (await Service.FindBySlugAsync("pixel-forge"))!;
    Assert.Empty(IconReader.RequestedUrls);
    Assert.Equivalent(before with { NeedsReview = false }, after, strict: true);
  }

  [Fact]
  public async Task MarkReviewedAsync_UnknownCompany_Throws()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.MarkReviewedAsync(Guid.NewGuid()));
  }

  [Fact]
  public async Task SearchAsync_ExposesNeedsReview()
  {
    await Service.CreateAsync(Input(slug: "flagged", name: "Flagged"), needsReview: true);
    await Service.CreateAsync(Input(slug: "reviewed", name: "Reviewed"), needsReview: false);

    var items = await Service.SearchAsync(null);

    Assert.True(items.Single(i => i.Slug == "flagged").NeedsReview);
    Assert.False(items.Single(i => i.Slug == "reviewed").NeedsReview);
  }

  [Fact]
  public async Task FillCareersAsync_EmptyCompany_SetsCareersUrlAndBoard()
  {
    var created = await Service.CreateAsync(CareersInput());

    var changed = await Service.FillCareersAsync(created.Id, "https://boards.greenhouse.io/pixelforge");

    Assert.True(changed);
    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal("https://boards.greenhouse.io/pixelforge", found!.CareersUrl);
    Assert.Equal(AtsProvider.Greenhouse, found.AtsProvider);
    Assert.Equal("pixelforge", found.AtsBoardSlug);
  }

  [Fact]
  public async Task FillCareersAsync_UnknownHost_SetsOnlyCareersUrl()
  {
    var created = await Service.CreateAsync(CareersInput());

    var changed = await Service.FillCareersAsync(created.Id, "https://pixelforge.example/careers");

    Assert.True(changed);
    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal("https://pixelforge.example/careers", found!.CareersUrl);
    Assert.Null(found.AtsProvider);
  }

  [Fact]
  public async Task FillCareersAsync_ExistingCareersUrl_IsNotOverwrittenButBoardIsFilled()
  {
    var created = await Service.CreateAsync(CareersInput(careersUrl: "https://pixelforge.example/jobs"));

    var changed = await Service.FillCareersAsync(created.Id, "https://boards.greenhouse.io/pixelforge");

    Assert.True(changed);
    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal("https://pixelforge.example/jobs", found!.CareersUrl);
    Assert.Equal(AtsProvider.Greenhouse, found.AtsProvider);
  }

  [Fact]
  public async Task FillCareersAsync_ExistingCareersUrlWithDetectableBoardMissing_ReturnsFalseWhenNothingToFill()
  {
    var created = await Service.CreateAsync(CareersInput(careersUrl: "https://pixelforge.example/jobs"));

    var changed = await Service.FillCareersAsync(created.Id, "https://pixelforge.example/other");

    Assert.False(changed);
    Assert.Equal("https://pixelforge.example/jobs", (await Service.FindBySlugAsync("pixel-forge"))!.CareersUrl);
  }

  [Fact]
  public async Task FillCareersAsync_ExistingBoard_IsNotOverwritten()
  {
    var created = await Service.CreateAsync(CareersInput(careersUrl: "https://jobs.lever.co/pixel-forge"));

    var changed = await Service.FillCareersAsync(created.Id, "https://boards.greenhouse.io/pixelforge");

    Assert.False(changed);
    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(AtsProvider.Lever, found!.AtsProvider);
    Assert.Equal("pixel-forge", found.AtsBoardSlug);
  }

  [Fact]
  public async Task FillCareersAsync_SameValuesAlreadySet_ReturnsFalse()
  {
    var created = await Service.CreateAsync(CareersInput(careersUrl: "https://boards.greenhouse.io/pixelforge"));

    var changed = await Service.FillCareersAsync(created.Id, "https://boards.greenhouse.io/pixelforge");

    Assert.False(changed);
  }

  [Fact]
  public async Task FillCareersAsync_LeavesNeedsReviewAlone()
  {
    var flagged = await Service.CreateAsync(CareersInput(slug: "flagged", name: "Flagged"), needsReview: true);
    var reviewed = await Service.CreateAsync(CareersInput(slug: "reviewed", name: "Reviewed"), needsReview: false);

    await Service.FillCareersAsync(flagged.Id, "https://boards.greenhouse.io/flagged");
    await Service.FillCareersAsync(reviewed.Id, "https://boards.greenhouse.io/reviewed");

    Assert.True((await Service.FindBySlugAsync("flagged"))!.NeedsReview);
    Assert.False((await Service.FindBySlugAsync("reviewed"))!.NeedsReview);
  }

  [Fact]
  public async Task FillCareersAsync_BoardOwnedByAnotherCompany_Throws()
  {
    await Service.CreateAsync(CareersInput(slug: "owner", name: "Owner", careersUrl: "https://boards.greenhouse.io/shared"));
    var other = await Service.CreateAsync(CareersInput(slug: "other", name: "Other"));

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.FillCareersAsync(other.Id, "https://boards.greenhouse.io/shared"));

    Assert.Null((await Service.FindBySlugAsync("other"))!.CareersUrl);
  }

  [Fact]
  public async Task FillCareersAsync_UnknownCompany_Throws()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(
      () => Service.FillCareersAsync(Guid.NewGuid(), "https://boards.greenhouse.io/pixelforge"));
  }
}
