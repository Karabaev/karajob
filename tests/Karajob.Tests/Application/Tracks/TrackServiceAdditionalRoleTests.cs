using Karajob.Application.Catalogs;
using Karajob.Application.Common;
using Karajob.Application.Tracks;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.Tracks;

public class TrackServiceAdditionalRoleTests : TrackServiceFixture
{
  private static readonly Guid Primary = SeedData.UnityDeveloperRoleId;
  private static readonly Guid Unreal = SeedData.UnrealDeveloperRoleId;

  [Fact]
  public async Task CreateAsync_WithAdditionalRoles_PersistsThemAndReturnsThem()
  {
    var artist = await CreateRoleAsync("Technical Artist");

    var created = await Service.CreateAsync(Input(additionalRoleIds: [Unreal, artist]));

    Assert.Equal(new[] { Unreal, artist }.Order(), created.AdditionalRoleIds.Order());
    var found = await Service.FindAsync(created.Id);
    Assert.Equal(Primary, found!.RoleId);
    Assert.Equal(new[] { Unreal, artist }.Order(), found.AdditionalRoleIds.Order());
  }

  [Fact]
  public async Task CreateAsync_PrimaryAndDuplicatesInAdditional_AreDropped()
  {
    var created = await Service.CreateAsync(Input(additionalRoleIds: [Primary, Unreal, Unreal]));

    Assert.Equal([Unreal], (await Service.FindAsync(created.Id))!.AdditionalRoleIds);
  }

  [Fact]
  public async Task ListAsync_TrackWithAdditionalRoles_ReturnsTheirIdsPerTrack()
  {
    var artist = await CreateRoleAsync("Technical Artist");
    var with = await Service.CreateAsync(Input(name: "With", additionalRoleIds: [Unreal, artist]));
    var without = await Service.CreateAsync(Input(name: "Without"));

    var items = await Service.ListAsync();

    Assert.Equal(new[] { Unreal, artist }.Order(), items.Single(i => i.Id == with.Id).AdditionalRoleIds.Order());
    Assert.Empty(items.Single(i => i.Id == without.Id).AdditionalRoleIds);
  }

  [Fact]
  public async Task CreateAsync_UnknownAdditionalRole_ThrowsValidationWithKeyAndMessage()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(Input(additionalRoleIds: [Unreal, Guid.NewGuid()])));

    Assert.Equal("Role not found", exception.Errors[nameof(TrackInput.AdditionalRoleIds)]);
    Assert.Empty(await Service.ListAsync());
  }

  [Fact]
  public async Task UpdateAsync_UnknownAdditionalRole_ThrowsValidationAndKeepsOldRoles()
  {
    var created = await Service.CreateAsync(Input(additionalRoleIds: [Unreal]));

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateAsync(created.Id, Input(additionalRoleIds: [Guid.NewGuid()])));

    Assert.Equal("Role not found", exception.Errors[nameof(TrackInput.AdditionalRoleIds)]);
    Assert.Equal([Unreal], (await Service.FindAsync(created.Id))!.AdditionalRoleIds);
  }

  [Fact]
  public async Task UpdateAsync_OtherAdditionalRoles_ReplacesThem()
  {
    var artist = await CreateRoleAsync("Technical Artist");
    var producer = await CreateRoleAsync("Producer");
    var created = await Service.CreateAsync(Input(additionalRoleIds: [Unreal, artist]));

    var updated = await Service.UpdateAsync(created.Id, Input(additionalRoleIds: [artist, producer]));

    Assert.Equal(new[] { artist, producer }.Order(), updated.AdditionalRoleIds.Order());
    Assert.Equal(new[] { artist, producer }.Order(), (await Service.FindAsync(created.Id))!.AdditionalRoleIds.Order());
    await using var context = Database.CreateContext(SeedData.OwnerId);
    Assert.Equal(2, await context.TrackRoles.CountAsync(r => r.TrackId == created.Id));
  }

  [Fact]
  public async Task UpdateAsync_NoAdditionalRoles_RemovesAll()
  {
    var created = await Service.CreateAsync(Input(additionalRoleIds: [Unreal]));
    Assert.Equal([Unreal], (await Service.FindAsync(created.Id))!.AdditionalRoleIds);

    await Service.UpdateAsync(created.Id, Input(additionalRoleIds: []));

    Assert.Empty((await Service.FindAsync(created.Id))!.AdditionalRoleIds);
    await using var context = Database.CreateContext(SeedData.OwnerId);
    Assert.Equal(0, await context.TrackRoles.CountAsync());
  }

  [Fact]
  public async Task UpdateAsync_AdditionalRoleBecomesPrimary_IsRemovedFromAdditional()
  {
    var artist = await CreateRoleAsync("Technical Artist");
    var created = await Service.CreateAsync(Input(additionalRoleIds: [Unreal, artist]));

    await Service.UpdateAsync(created.Id, Input(roleId: Unreal, additionalRoleIds: [Unreal, artist]));

    var found = await Service.FindAsync(created.Id);
    Assert.Equal(Unreal, found!.RoleId);
    Assert.Equal([artist], found.AdditionalRoleIds);
  }

  [Fact]
  public async Task DeleteAsync_TrackWithAdditionalRoles_RemovesTheirRows()
  {
    var created = await Service.CreateAsync(Input(additionalRoleIds: [Unreal]));
    await using (var context = Database.CreateContext(SeedData.OwnerId))
    {
      Assert.Equal(1, await context.TrackRoles.CountAsync());
    }

    await Service.DeleteAsync(created.Id);

    await using var after = Database.CreateContext(SeedData.OwnerId);
    Assert.Equal(0, await after.TrackRoles.IgnoreQueryFilters().CountAsync());
  }

  [Fact]
  public async Task CreateAsync_AdditionalRoles_BelongToTheCreatingProfileOnly()
  {
    var other = await PersistenceFixtures.AddUserAsync(Database);

    var created = await ServiceFor(other.Id).CreateAsync(Input(additionalRoleIds: [Unreal]));

    await using var otherContext = Database.CreateContext(other.Id);
    var row = Assert.Single(await otherContext.TrackRoles.ToListAsync());
    Assert.Equal(other.Id, row.UserId);
    Assert.Equal(created.Id, row.TrackId);
    await using var ownerContext = Database.CreateContext(SeedData.OwnerId);
    Assert.Empty(await ownerContext.TrackRoles.ToListAsync());
  }

  private async Task<Guid> CreateRoleAsync(string name)
  {
    var catalogs = TestDbContextFactory.CreateCatalogService(Database, SeedData.OwnerId);
    return (await catalogs.CreateAsync(CatalogKind.Role, new CatalogInput(name))).Id;
  }
}
