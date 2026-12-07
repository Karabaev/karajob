using Karajob.Application.MasterProfiles;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.MasterProfiles;

public class MasterProfileServiceCurrentTextTests : MasterProfileServiceFixture
{
  [Fact]
  public async Task GetCurrentTextAsync_NoProfile_ReturnsNotExistingWithNulls()
  {
    var result = await Service.GetCurrentTextAsync();

    Assert.False(result.Exists);
    Assert.Null(result.VersionId);
    Assert.Null(result.Markdown);
    Assert.Null(result.SavedAt);
  }

  [Fact]
  public async Task GetCurrentTextAsync_NoProfile_CreatesNoRows()
  {
    await Service.GetCurrentTextAsync();

    await using var context = Database.CreateContext(SeedData.OwnerId);
    Assert.Equal(0, await context.MasterProfiles.IgnoreQueryFilters().CountAsync());
    Assert.Equal(0, await context.MasterProfileVersions.IgnoreQueryFilters().CountAsync());
  }

  [Fact]
  public async Task GetCurrentTextAsync_AfterSave_ReturnsSavedMarkdownVersionAndTime()
  {
    await Service.GetAsync();
    Clock.UtcNow = Now.AddDays(1);
    var saved = await Service.SaveAsync(new MasterProfileInput("# Saved text", null));

    var result = await Service.GetCurrentTextAsync();

    Assert.True(result.Exists);
    Assert.Equal("# Saved text", result.Markdown);
    Assert.Equal(saved.CurrentVersionId, result.VersionId);
    Assert.Equal(Now.AddDays(1), result.SavedAt);
  }

  [Fact]
  public async Task GetCurrentTextAsync_SeveralVersions_ReturnsTheNewest()
  {
    await Service.SaveAsync(new MasterProfileInput("# First", null));
    Clock.UtcNow = Now.AddDays(1);
    var second = await Service.SaveAsync(new MasterProfileInput("# Second", null));

    var result = await Service.GetCurrentTextAsync();

    Assert.Equal("# Second", result.Markdown);
    Assert.Equal(second.CurrentVersionId, result.VersionId);
    Assert.Equal(Now.AddDays(1), result.SavedAt);
  }

  [Fact]
  public async Task GetCurrentTextAsync_AnotherUsersProfile_IsNotVisible()
  {
    await Service.SaveAsync(new MasterProfileInput("# Owner text", null));
    var other = await PersistenceFixtures.AddUserAsync(Database);

    var result = await ServiceFor(other.Id).GetCurrentTextAsync();

    Assert.False(result.Exists);
    Assert.Null(result.Markdown);
  }
}
