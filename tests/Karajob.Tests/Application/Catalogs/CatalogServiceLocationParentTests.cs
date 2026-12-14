using Karajob.Application.Catalogs;
using Karajob.Application.Common;
using Karajob.Application.Resources;
using Karajob.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Catalogs;

public class CatalogServiceLocationParentTests : CatalogServiceFixture
{
  private static Guid Eu => SeedData.EuLocationId;
  private static Guid Usa => SeedData.UsaLocationId;
  private static Guid Serbia => SeedData.SerbiaLocationId;

  [Fact]
  public async Task ListAsync_LocationWithoutParents_ReturnsEmptyParentIds()
  {
    var items = await Service.ListAsync(CatalogKind.Location);

    Assert.All(items, i => Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<Guid>>(i.ParentIds)));
  }

  [Theory]
  [InlineData(CatalogKind.Role)]
  [InlineData(CatalogKind.Language)]
  [InlineData(CatalogKind.Platform)]
  [InlineData(CatalogKind.Currency)]
  [InlineData(CatalogKind.Engine)]
  public async Task ListAsync_NonLocationKind_ReturnsNullParentIds(CatalogKind kind)
  {
    var items = await Service.ListAsync(kind);

    Assert.All(items, i => Assert.Null(i.ParentIds));
  }

  [Fact]
  public async Task CreateAsync_Location_ReturnsEmptyParentIds()
  {
    var created = await Service.CreateAsync(CatalogKind.Location, new CatalogInput("Europe"));

    Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<Guid>>(created.ParentIds));
  }

  [Fact]
  public async Task UpdateLocationAsync_SeveralParents_ReturnsAndListsThem()
  {
    var updated = await Service.UpdateLocationAsync(Serbia, "Serbia", "Europe/Belgrade", null, [Eu, Usa]);

    AssertParents(updated.ParentIds, Eu, Usa);
    AssertParents(await ParentsOfAsync(Serbia), Eu, Usa);
    AssertParents(await ParentsOfAsync(Eu));
  }

  [Fact]
  public async Task UpdateLocationAsync_DuplicateParentIds_StoresEachOnce()
  {
    var updated = await Service.UpdateLocationAsync(Serbia, "Serbia", null, null, [Eu, Eu]);

    AssertParents(updated.ParentIds, Eu);
    AssertParents(await ParentsOfAsync(Serbia), Eu);
  }

  [Fact]
  public async Task UpdateLocationAsync_NullParentIds_KeepsExistingParents()
  {
    await SetParentsAsync(Serbia, Eu);

    var updated = await Service.UpdateLocationAsync(Serbia, "Srbija", "Europe/Belgrade", null);

    AssertParents(updated.ParentIds, Eu);
    AssertParents(await ParentsOfAsync(Serbia), Eu);
  }

  [Fact]
  public async Task UpdateLocationAsync_EmptyParentIds_ClearsParents()
  {
    await SetParentsAsync(Serbia, Eu);
    AssertParents(await ParentsOfAsync(Serbia), Eu);

    var updated = await Service.UpdateLocationAsync(Serbia, "Serbia", null, null, []);

    Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<Guid>>(updated.ParentIds));
    Assert.Empty((await ParentsOfAsync(Serbia))!);
  }

  [Fact]
  public async Task UpdateLocationAsync_OtherParentIds_ReplacesThemKeepingTheSharedOne()
  {
    var europe = await CreateLocationAsync("Europe");
    await SetParentsAsync(Serbia, Eu, Usa);

    var updated = await Service.UpdateLocationAsync(Serbia, "Serbia", null, null, [Eu, europe]);

    AssertParents(updated.ParentIds, Eu, europe);
    AssertParents(await ParentsOfAsync(Serbia), Eu, europe);
  }

  [Fact]
  public async Task UpdateLocationAsync_DiamondShapedHierarchy_IsNotACycle()
  {
    var europe = await CreateLocationAsync("Europe");
    var balkans = await CreateLocationAsync("Balkans");
    await SetParentsAsync(Eu, europe);
    await SetParentsAsync(balkans, europe);

    await SetParentsAsync(Serbia, Eu, balkans, europe);

    AssertParents(await ParentsOfAsync(Serbia), Eu, balkans, europe);
  }

  [Fact]
  public async Task UpdateLocationAsync_UnknownParent_ThrowsValidationWithParentIdsKey()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => SetParentsAsync(Serbia, Eu, Guid.NewGuid()));

    AssertParentError(exception, "Error.ParentNotFound");
  }

  [Fact]
  public async Task UpdateLocationAsync_EmptyGuidParent_ThrowsValidationWithParentIdsKey()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => SetParentsAsync(Serbia, Guid.Empty));

    AssertParentError(exception, "Error.ParentNotFound");
  }

  [Fact]
  public async Task UpdateLocationAsync_ParentIdOfNonLocationEntry_ThrowsValidationWithParentIdsKey()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => SetParentsAsync(Serbia, SeedData.UnityDeveloperRoleId));

    AssertParentError(exception, "Error.ParentNotFound");
  }

  [Fact]
  public async Task UpdateLocationAsync_ItselfAsParent_ThrowsCycleValidation()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => SetParentsAsync(Serbia, Serbia));

    AssertParentError(exception, "Error.LocationCycle");
  }

  [Fact]
  public async Task UpdateLocationAsync_OwnChildAsParent_ThrowsCycleValidation()
  {
    await SetParentsAsync(Serbia, Eu);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => SetParentsAsync(Eu, Serbia));

    AssertParentError(exception, "Error.LocationCycle");
    Assert.Empty((await ParentsOfAsync(Eu))!);
  }

  [Fact]
  public async Task UpdateLocationAsync_OwnGrandchildAsParent_ThrowsCycleValidation()
  {
    var belgrade = await CreateLocationAsync("Belgrade");
    await SetParentsAsync(Serbia, Eu);
    await SetParentsAsync(belgrade, Serbia);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => SetParentsAsync(Eu, Usa, belgrade));

    AssertParentError(exception, "Error.LocationCycle");
    Assert.Empty((await ParentsOfAsync(Eu))!);
  }

  [Fact]
  public async Task UpdateLocationAsync_UnknownParent_SavesNothingNotEvenTheName()
  {
    await SetParentsAsync(Serbia, Eu);

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateLocationAsync(Serbia, "Renamed", "Europe/Berlin", null, [Usa, Guid.NewGuid()]));

    var item = await ItemAsync(Serbia);
    Assert.Equal("Serbia", item.Name);
    Assert.Equal("Europe/Belgrade", item.TimeZoneId);
    AssertParents(item.ParentIds, Eu);
  }

  [Fact]
  public async Task UpdateLocationAsync_Cycle_SavesNothingNotEvenTheName()
  {
    await SetParentsAsync(Serbia, Eu);

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateLocationAsync(Eu, "Renamed", "Europe/Berlin", null, [Serbia]));

    var item = await ItemAsync(Eu);
    Assert.Equal("EU", item.Name);
    Assert.Null(item.TimeZoneId);
    Assert.Empty(item.ParentIds!);
  }

  [Fact]
  public async Task DeleteAsync_LocationThatIsAParent_ThrowsInUseAndKeepsIt()
  {
    var europe = await CreateLocationAsync("Europe");
    await SetParentsAsync(Serbia, europe);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.DeleteAsync(CatalogKind.Location, europe));

    Assert.Equal(Localized("Error.InUse"), exception.Errors[string.Empty]);
    Assert.Contains(await Service.ListAsync(CatalogKind.Location), i => i.Id == europe);
  }

  [Fact]
  public async Task DeleteAsync_ChildLocation_RemovesItAndItsOwnLinks()
  {
    var europe = await CreateLocationAsync("Europe");
    var belgrade = await CreateLocationAsync("Belgrade");
    await SetParentsAsync(belgrade, europe);
    AssertParents(await ParentsOfAsync(belgrade), europe);

    await Service.DeleteAsync(CatalogKind.Location, belgrade);

    Assert.DoesNotContain(await Service.ListAsync(CatalogKind.Location), i => i.Id == belgrade);
    await Service.DeleteAsync(CatalogKind.Location, europe);
    Assert.DoesNotContain(await Service.ListAsync(CatalogKind.Location), i => i.Id == europe);
  }

  private static void AssertParents(IReadOnlyList<Guid>? actual, params Guid[] expected)
  {
    Assert.NotNull(actual);
    Assert.Equal(expected.Order(), actual.Order());
  }

  private static void AssertParentError(ValidationFailedException exception, string resourceKey)
  {
    var error = Assert.Single(exception.Errors);
    Assert.Equal(nameof(CatalogListItem.ParentIds), error.Key);
    Assert.Equal(Localized(resourceKey), error.Value);
  }

  private static string Localized(string resourceKey)
  {
    var text = TestLocalizer.For<CatalogMessages>()[resourceKey];
    Assert.False(text.ResourceNotFound, $"Missing resource {resourceKey}");
    return text.Value;
  }

  private async Task<Guid> CreateLocationAsync(string name)
  {
    return (await Service.CreateAsync(CatalogKind.Location, new CatalogInput(name))).Id;
  }

  private async Task<CatalogListItem> ItemAsync(Guid id)
  {
    return (await Service.ListAsync(CatalogKind.Location)).Single(i => i.Id == id);
  }

  private async Task<IReadOnlyList<Guid>?> ParentsOfAsync(Guid id)
  {
    return (await ItemAsync(id)).ParentIds;
  }

  private async Task SetParentsAsync(Guid id, params Guid[] parentIds)
  {
    var item = await ItemAsync(id);
    await Service.UpdateLocationAsync(id, item.Name, item.TimeZoneId, item.Code, parentIds);
  }
}
