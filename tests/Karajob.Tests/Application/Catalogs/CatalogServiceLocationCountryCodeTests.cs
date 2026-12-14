using Karajob.Application.Catalogs;
using Karajob.Application.Common;
using Karajob.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Catalogs;

public class CatalogServiceLocationCountryCodeTests : CatalogServiceFixture
{
  [Fact]
  public async Task ListAsync_SeededLocations_ReturnCountryCodes()
  {
    var items = await Service.ListAsync(CatalogKind.Location);

    Assert.Equal("eu", items.Single(i => i.Id == SeedData.EuLocationId).Code);
    Assert.Equal("us", items.Single(i => i.Id == SeedData.UsaLocationId).Code);
    Assert.Equal("rs", items.Single(i => i.Id == SeedData.SerbiaLocationId).Code);
  }

  [Fact]
  public async Task CreateAsync_LocationWithCode_ReturnsAndPersistsLowercaseCode()
  {
    var created = await Service.CreateAsync(CatalogKind.Location, new CatalogInput("Montenegro", "  ME "));

    Assert.Equal("me", created.Code);
    Assert.Equal("me", (await FindAsync(created.Id)).Code);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task CreateAsync_LocationWithBlankCode_CreatesItWithoutCode(string? code)
  {
    var created = await Service.CreateAsync(CatalogKind.Location, new CatalogInput("Remote land", code));

    Assert.Null(created.Code);
    Assert.Null((await FindAsync(created.Id)).Code);
  }

  [Theory]
  [InlineData("m")]
  [InlineData("mne")]
  [InlineData("m1")]
  public async Task CreateAsync_LocationWithInvalidCode_ThrowsValidationWithCodeKeyAndSavesNothing(string code)
  {
    var before = (await Service.ListAsync(CatalogKind.Location)).Count;

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(CatalogKind.Location, new CatalogInput("Montenegro", code)));

    Assert.Contains(nameof(CatalogInput.Code), exception.Errors.Keys);
    Assert.Equal(before, (await Service.ListAsync(CatalogKind.Location)).Count);
  }

  [Fact]
  public async Task CreateAsync_LocationWithCodeOfAnotherLocation_IsAllowed()
  {
    var created = await Service.CreateAsync(CatalogKind.Location, new CatalogInput("Belgrade", "rs"));

    Assert.Equal("rs", created.Code);
    Assert.Equal(2, (await Service.ListAsync(CatalogKind.Location)).Count(i => i.Code == "rs"));
  }

  [Fact]
  public async Task UpdateLocationAsync_NewCode_ReturnsAndPersistsLowercaseCode()
  {
    var updated = await Service.UpdateLocationAsync(SeedData.SerbiaLocationId, "Serbia", null, " ME ");

    Assert.Equal("me", updated.Code);
    Assert.Equal("me", (await FindAsync(SeedData.SerbiaLocationId)).Code);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task UpdateLocationAsync_BlankCode_ClearsExistingCode(string? code)
  {
    var updated = await Service.UpdateLocationAsync(SeedData.SerbiaLocationId, "Serbia", null, code);

    Assert.Null(updated.Code);
    Assert.Null((await FindAsync(SeedData.SerbiaLocationId)).Code);
  }

  [Fact]
  public async Task UpdateLocationAsync_CodeOfAnotherLocation_IsAllowed()
  {
    var updated = await Service.UpdateLocationAsync(SeedData.SerbiaLocationId, "Serbia", null, "eu");

    Assert.Equal("eu", updated.Code);
  }

  [Fact]
  public async Task UpdateLocationAsync_InvalidCode_ThrowsValidationWithCodeKeyAndSavesNothing()
  {
    var before = await FindAsync(SeedData.SerbiaLocationId);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateLocationAsync(SeedData.SerbiaLocationId, "Renamed", "Europe/Berlin", "srb"));

    Assert.Equal([nameof(CatalogInput.Code)], exception.Errors.Keys);
    var after = await FindAsync(SeedData.SerbiaLocationId);
    Assert.Equal((before.Name, before.Code, before.TimeZoneId), (after.Name, after.Code, after.TimeZoneId));
  }

  private async Task<CatalogListItem> FindAsync(Guid id)
  {
    return (await Service.ListAsync(CatalogKind.Location)).Single(i => i.Id == id);
  }
}
