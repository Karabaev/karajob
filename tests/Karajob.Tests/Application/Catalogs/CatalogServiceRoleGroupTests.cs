using Karajob.Application.Catalogs;
using Karajob.Application.Common;
using Karajob.Domain.Catalogs;
using Karajob.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Catalogs;

public class CatalogServiceRoleGroupTests : CatalogServiceFixture
{
  private async Task<CatalogListItem> LoadRoleAsync(Guid id)
  {
    return (await Service.ListAsync(CatalogKind.Role)).Single(i => i.Id == id);
  }

  [Fact]
  public async Task ListAsync_Roles_HaveNoGroupByDefault()
  {
    var items = await Service.ListAsync(CatalogKind.Role);

    Assert.All(items, i => Assert.Null(i.Group));
  }

  [Fact]
  public async Task UpdateRoleAsync_NameAndGroup_ReturnsUpdatedItemAndPersists()
  {
    var updated = await Service.UpdateRoleAsync(SeedData.UnityDeveloperRoleId, "  Unity Programmer ", "  Gameplay ");

    Assert.Equal(SeedData.UnityDeveloperRoleId, updated.Id);
    Assert.Equal("Unity Programmer", updated.Name);
    Assert.Equal("Gameplay", updated.Group);
    var stored = await LoadRoleAsync(SeedData.UnityDeveloperRoleId);
    Assert.Equal("Unity Programmer", stored.Name);
    Assert.Equal("Gameplay", stored.Group);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task UpdateRoleAsync_NullOrBlankGroup_ClearsExistingGroup(string? group)
  {
    await Service.UpdateRoleAsync(SeedData.UnityDeveloperRoleId, "Unity Developer", "Gameplay");

    var updated = await Service.UpdateRoleAsync(SeedData.UnityDeveloperRoleId, "Unity Developer", group);

    Assert.Null(updated.Group);
    Assert.Null((await LoadRoleAsync(SeedData.UnityDeveloperRoleId)).Group);
  }

  [Fact]
  public async Task UpdateRoleAsync_DuplicateName_ThrowsValidationWithNameKeyAndSavesNothing()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateRoleAsync(SeedData.UnityDeveloperRoleId, "unreal developer", "Gameplay"));

    Assert.Contains(nameof(CatalogInput.Name), exception.Errors.Keys);
    var stored = await LoadRoleAsync(SeedData.UnityDeveloperRoleId);
    Assert.Equal("Unity Developer", stored.Name);
    Assert.Null(stored.Group);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public async Task UpdateRoleAsync_BlankName_ThrowsValidationWithNameKey(string name)
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateRoleAsync(SeedData.UnityDeveloperRoleId, name, "Gameplay"));

    Assert.Contains(nameof(CatalogInput.Name), exception.Errors.Keys);
  }

  [Fact]
  public async Task UpdateRoleAsync_GroupTooLong_ThrowsValidationWithGroupKeyAndSavesNothing()
  {
    await Service.UpdateRoleAsync(SeedData.UnityDeveloperRoleId, "Unity Developer", "Gameplay");

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateRoleAsync(SeedData.UnityDeveloperRoleId, "Renamed", new string('g', Role.GroupMaxLength + 1)));

    Assert.Contains(nameof(CatalogListItem.Group), exception.Errors.Keys);
    Assert.DoesNotContain(nameof(CatalogInput.Name), exception.Errors.Keys);
    var stored = await LoadRoleAsync(SeedData.UnityDeveloperRoleId);
    Assert.Equal("Unity Developer", stored.Name);
    Assert.Equal("Gameplay", stored.Group);
  }

  [Fact]
  public async Task UpdateRoleAsync_PaddedGroupOfMaxLength_IsAccepted()
  {
    var group = new string('g', Role.GroupMaxLength);

    var updated = await Service.UpdateRoleAsync(SeedData.UnityDeveloperRoleId, "Unity Developer", $"  {group}  ");

    Assert.Equal(group, updated.Group);
  }

  [Fact]
  public async Task UpdateRoleAsync_UnknownId_ThrowsKeyNotFound()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.UpdateRoleAsync(Guid.NewGuid(), "Anything", "Gameplay"));
  }
}
