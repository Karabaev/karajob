using Karajob.Application.Catalogs;
using Karajob.Application.Scanning;
using Karajob.Application.Tracks;
using Karajob.Domain.Tracks;
using Karajob.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Scanning;

public class ScanServiceRoleTests : ScanFeedFixture
{
  [Fact]
  public async Task RunAsync_TitleNamesAdditionalRole_CardGetsThatRole()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    var artist = await CreateRoleAsync("Technical Artist");
    await CreateRoleTrackAsync("Multi", SeedData.UnityDeveloperRoleId, [artist]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Senior Technical Artist")]));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(artist, vacancy.RoleId);
  }

  [Fact]
  public async Task RunAsync_TitleNamesNoRoleOfTrack_CardGetsPrimaryRole()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    var artist = await CreateRoleAsync("Technical Artist");
    await CreateRoleTrackAsync("Multi", SeedData.UnityDeveloperRoleId, [artist]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Senior Programmer")]));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(SeedData.UnityDeveloperRoleId, vacancy.RoleId);
  }

  [Fact]
  public async Task RunAsync_PostingMatchesTwoTracks_CardRoleComesFromTheFirstTrack()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    var artist = await CreateRoleAsync("Technical Artist");
    await CreateRoleTrackAsync("Older", SeedData.UnityDeveloperRoleId, [artist]);
    Clock.UtcNow = Now.AddMinutes(1);
    await CreateRoleTrackAsync("Newer", SeedData.UnrealDeveloperRoleId, []);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Senior Unreal Developer / Technical Artist")]));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(2, vacancy.Matches.Count);
    Assert.Equal(artist, vacancy.RoleId);
  }

  [Fact]
  public async Task RunAsync_FeedPageTitleNamesAdditionalRole_CardGetsThatRole()
  {
    await AddFeedBoardAsync();
    var artist = await CreateRoleAsync("Technical Artist");
    await CreateRoleTrackAsync("Multi", SeedData.UnityDeveloperRoleId, [artist]);
    FeedReturns(Entry(title: "Senior opening"));
    Pages.Returns(JobUrl, Page(title: "Senior Technical Artist"));

    await RunAsync();

    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Equal(artist, vacancy.RoleId);
  }

  private async Task<Guid> CreateRoleAsync(string name)
  {
    var catalogs = TestDbContextFactory.CreateCatalogService(Database, OwnerId);
    return (await catalogs.CreateAsync(CatalogKind.Role, new CatalogInput(name))).Id;
  }

  private async Task CreateRoleTrackAsync(string name, Guid roleId, IReadOnlyList<Guid> additionalRoleIds)
  {
    var tracks = TestDbContextFactory.CreateTrackService(Database, OwnerId, Clock);
    await tracks.CreateAsync(new TrackInput(
      name, roleId, [], [], [], [], ["Senior"], [], WorkFormat.Remote, SeedData.EnglishLanguageId, null, null, TrackStatus.Active, additionalRoleIds));
  }
}
