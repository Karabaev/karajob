using Karajob.Application.Common;
using Karajob.Application.Companies;
using Karajob.Domain.Companies;

namespace Karajob.Tests.Application.Companies;

public class CompanyServiceAtsRegionTests : CompanyServiceFixture
{
  private static CompanyInput RegionInput(
    string? careersUrl = null,
    AtsProvider? provider = null,
    string? boardSlug = null,
    AtsRegion region = AtsRegion.Global)
  {
    return new CompanyInput("pixel-forge", "Pixel Forge", null, null, [], [], [], careersUrl, provider, boardSlug, region);
  }

  [Fact]
  public async Task CreateAsync_EuLeverCareersUrl_SavesDetectedEuBoard()
  {
    await Service.CreateAsync(RegionInput(careersUrl: "https://jobs.eu.lever.co/acme"));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(AtsProvider.Lever, found!.AtsProvider);
    Assert.Equal("acme", found.AtsBoardSlug);
    Assert.Equal(AtsRegion.Eu, found.AtsRegion);
  }

  [Fact]
  public async Task UpdateAsync_EuLeverCareersUrl_SavesDetectedEuBoard()
  {
    var created = await Service.CreateAsync(RegionInput());

    await Service.UpdateAsync(created.Id, RegionInput(careersUrl: "https://jobs.eu.lever.co/acme"));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(AtsProvider.Lever, found!.AtsProvider);
    Assert.Equal("acme", found.AtsBoardSlug);
    Assert.Equal(AtsRegion.Eu, found.AtsRegion);
  }

  [Fact]
  public async Task CreateAsync_ExplicitLeverEu_KeepsRegion()
  {
    var created = await Service.CreateAsync(RegionInput(provider: AtsProvider.Lever, boardSlug: "acme", region: AtsRegion.Eu));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(AtsRegion.Eu, created.AtsRegion);
    Assert.Equal(AtsRegion.Eu, found!.AtsRegion);
  }

  [Fact]
  public async Task UpdateAsync_ExplicitLeverEu_KeepsRegion()
  {
    var created = await Service.CreateAsync(RegionInput());

    await Service.UpdateAsync(created.Id, RegionInput(provider: AtsProvider.Lever, boardSlug: "acme", region: AtsRegion.Eu));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(AtsRegion.Eu, found!.AtsRegion);
  }

  [Fact]
  public async Task UpdateAsync_EuBoardChangedToGlobalLever_ResetsRegion()
  {
    var created = await Service.CreateAsync(RegionInput(provider: AtsProvider.Lever, boardSlug: "acme", region: AtsRegion.Eu));

    await Service.UpdateAsync(created.Id, RegionInput(provider: AtsProvider.Lever, boardSlug: "acme"));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(AtsRegion.Global, found!.AtsRegion);
  }

  [Fact]
  public async Task CreateAsync_EuWithAshby_ReportsAtsRegionErrorAndSavesNothing()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(RegionInput(provider: AtsProvider.Ashby, boardSlug: "acme", region: AtsRegion.Eu)));

    Assert.Equal([nameof(CompanyInput.AtsRegion)], exception.Errors.Keys);
    Assert.NotEmpty(exception.Errors[nameof(CompanyInput.AtsRegion)]);
    Assert.Empty(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task UpdateAsync_EuWithAshby_ReportsAtsRegionError()
  {
    var created = await Service.CreateAsync(RegionInput());

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateAsync(created.Id, RegionInput(provider: AtsProvider.Ashby, boardSlug: "acme", region: AtsRegion.Eu)));

    Assert.Equal([nameof(CompanyInput.AtsRegion)], exception.Errors.Keys);
  }

  [Fact]
  public async Task CreateAsync_UndefinedRegion_ReportsAtsRegionError()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(RegionInput(provider: AtsProvider.Lever, boardSlug: "acme", region: (AtsRegion)5)));

    Assert.Equal([nameof(CompanyInput.AtsRegion)], exception.Errors.Keys);
  }
}
