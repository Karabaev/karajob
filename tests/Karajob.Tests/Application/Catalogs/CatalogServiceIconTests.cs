using Karajob.Application.Catalogs;
using Karajob.Application.Common;
using Karajob.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Catalogs;

public class CatalogServiceIconTests : CatalogServiceFixture
{
  private const string UnityDefault = "https://cdn.simpleicons.org/unity";

  [Fact]
  public async Task ListAsync_EngineWithoutStoredIcon_FallsBackToDefaultByName()
  {
    var items = await Service.ListAsync(CatalogKind.Engine);

    Assert.Equal(UnityDefault, items.Single(i => i.Id == SeedData.UnityEngineId).IconUrl);
  }

  [Fact]
  public async Task ListAsync_EngineWithoutDefault_ReturnsNullIcon()
  {
    var items = await Service.ListAsync(CatalogKind.Engine);

    Assert.Null(items.Single(i => i.Id == SeedData.DefoldEngineId).IconUrl);
  }

  [Fact]
  public async Task ListAsync_EngineWithStoredIcon_ReturnsStoredIconOverDefault()
  {
    await Service.UpdateIconAsync(CatalogKind.Engine, SeedData.UnityEngineId, "https://cdn.example.com/unity.png");

    var items = await Service.ListAsync(CatalogKind.Engine);

    Assert.Equal("https://cdn.example.com/unity.png", items.Single(i => i.Id == SeedData.UnityEngineId).IconUrl);
  }

  [Fact]
  public async Task ListAsync_PlatformPc_FallsBackToWindowsDefault()
  {
    var items = await Service.ListAsync(CatalogKind.Platform);

    Assert.Equal("https://cdn.jsdelivr.net/gh/devicons/devicon/icons/windows11/windows11-original.svg", items.Single(i => i.Id == SeedData.PcPlatformId).IconUrl);
  }

  [Fact]
  public async Task ListAsync_Languages_ReturnFlagByCode()
  {
    var items = await Service.ListAsync(CatalogKind.Language);

    Assert.Equal("https://flagcdn.com/ru.svg", items.Single(i => i.Id == SeedData.RussianLanguageId).IconUrl);
    Assert.Equal("https://flagcdn.com/gb.svg", items.Single(i => i.Id == SeedData.EnglishLanguageId).IconUrl);
  }

  [Fact]
  public async Task ListAsync_LocationWithCountryCode_ReturnsCountryFlag()
  {
    var created = await Service.CreateAsync(CatalogKind.Location, new CatalogInput("Belgrade", "rs"));

    var items = await Service.ListAsync(CatalogKind.Location);

    Assert.Equal("https://flagcdn.com/rs.svg", items.Single(i => i.Id == created.Id).IconUrl);
  }

  [Fact]
  public async Task ListAsync_LocationWithoutCountryCode_ReturnsNullIcon()
  {
    var created = await Service.CreateAsync(CatalogKind.Location, new CatalogInput("Nowhere"));

    var items = await Service.ListAsync(CatalogKind.Location);

    Assert.Null(items.Single(i => i.Id == created.Id).IconUrl);
  }

  [Theory]
  [InlineData(CatalogKind.Role)]
  [InlineData(CatalogKind.Currency)]
  public async Task ListAsync_RoleAndCurrency_ReturnNullIcon(CatalogKind kind)
  {
    var items = await Service.ListAsync(kind);

    Assert.All(items, i => Assert.Null(i.IconUrl));
  }

  [Fact]
  public async Task UpdateIconAsync_Engine_NormalizesReturnsAndPersists()
  {
    var updated = await Service.UpdateIconAsync(CatalogKind.Engine, SeedData.DefoldEngineId, " https://CDN.Example.com/defold.svg ");

    Assert.Equal("https://cdn.example.com/defold.svg", updated.IconUrl);
    var listed = (await Service.ListAsync(CatalogKind.Engine)).Single(i => i.Id == SeedData.DefoldEngineId);
    Assert.Equal("https://cdn.example.com/defold.svg", listed.IconUrl);
  }

  [Fact]
  public async Task UpdateIconAsync_Platform_Persists()
  {
    await Service.UpdateIconAsync(CatalogKind.Platform, SeedData.VrPlatformId, "https://cdn.example.com/vr.svg");

    var listed = (await Service.ListAsync(CatalogKind.Platform)).Single(i => i.Id == SeedData.VrPlatformId);
    Assert.Equal("https://cdn.example.com/vr.svg", listed.IconUrl);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task UpdateIconAsync_Blank_ClearsStoredIconAndRestoresDefault(string? value)
  {
    await Service.UpdateIconAsync(CatalogKind.Engine, SeedData.UnityEngineId, "https://cdn.example.com/unity.png");

    var updated = await Service.UpdateIconAsync(CatalogKind.Engine, SeedData.UnityEngineId, value);

    Assert.Equal(UnityDefault, updated.IconUrl);
    var listed = (await Service.ListAsync(CatalogKind.Engine)).Single(i => i.Id == SeedData.UnityEngineId);
    Assert.Equal(UnityDefault, listed.IconUrl);
  }

  [Theory]
  [InlineData("not a url")]
  [InlineData("ftp://cdn.example.com/a.svg")]
  public async Task UpdateIconAsync_InvalidUrl_ThrowsValidationWithIconUrlKeyAndKeepsStored(string value)
  {
    await Service.UpdateIconAsync(CatalogKind.Engine, SeedData.UnityEngineId, "https://cdn.example.com/unity.png");

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateIconAsync(CatalogKind.Engine, SeedData.UnityEngineId, value));

    Assert.Contains(nameof(CatalogListItem.IconUrl), exception.Errors.Keys);
    var listed = (await Service.ListAsync(CatalogKind.Engine)).Single(i => i.Id == SeedData.UnityEngineId);
    Assert.Equal("https://cdn.example.com/unity.png", listed.IconUrl);
  }

  [Theory]
  [InlineData(CatalogKind.Role)]
  [InlineData(CatalogKind.Location)]
  [InlineData(CatalogKind.Language)]
  [InlineData(CatalogKind.Currency)]
  public async Task UpdateIconAsync_UnsupportedKind_ThrowsArgumentOutOfRange(CatalogKind kind)
  {
    await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
      () => Service.UpdateIconAsync(kind, Guid.NewGuid(), "https://cdn.example.com/a.svg"));
  }

  [Theory]
  [InlineData(CatalogKind.Engine)]
  [InlineData(CatalogKind.Platform)]
  public async Task UpdateIconAsync_UnknownId_ThrowsKeyNotFound(CatalogKind kind)
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(
      () => Service.UpdateIconAsync(kind, Guid.NewGuid(), "https://cdn.example.com/a.svg"));
  }

  [Theory]
  [InlineData(CatalogKind.Engine)]
  [InlineData(CatalogKind.Platform)]
  public async Task CreateAsync_WithIcon_NormalizesReturnsAndPersists(CatalogKind kind)
  {
    var created = await Service.CreateAsync(kind, new CatalogInput("Phaser", IconUrl: "https://CDN.Example.com/phaser.svg"));

    Assert.Equal("https://cdn.example.com/phaser.svg", created.IconUrl);
    var listed = (await Service.ListAsync(kind)).Single(i => i.Id == created.Id);
    Assert.Equal("https://cdn.example.com/phaser.svg", listed.IconUrl);
  }

  [Theory]
  [InlineData(CatalogKind.Engine)]
  [InlineData(CatalogKind.Platform)]
  public async Task CreateAsync_WithInvalidIcon_ThrowsValidationWithIconUrlKey(CatalogKind kind)
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(kind, new CatalogInput("Phaser", IconUrl: "not a url")));

    Assert.Contains(nameof(CatalogListItem.IconUrl), exception.Errors.Keys);
    Assert.DoesNotContain(await Service.ListAsync(kind), i => i.Name == "Phaser");
  }
}
