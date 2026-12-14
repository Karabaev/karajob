using Karajob.Application.Catalogs;
using Karajob.Application.Cvs;
using Karajob.Application.Goals;
using Karajob.Application.SearchContexts;
using Karajob.Application.Tracks;
using Karajob.Application.Users;
using Karajob.Domain.Goals;
using Karajob.Domain.Tracks;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Application.Cvs;
using Karajob.Tests.Application.Tracks;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.SearchContexts;

public class SearchContextServiceTests : IAsyncLifetime
{
  private static readonly DateTime Start = new(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);
  private static readonly byte[] PdfBytes = [0x25, 0x50, 0x44, 0x46, 1, 2, 3];

  private readonly FixedTimeProvider clock = new(Start);
  private readonly InMemoryFileStorage storage = new();
  private SqliteTestDatabase database = null!;
  private SearchContextService service = null!;

  [Fact]
  public async Task GetAsync_FreshProfile_ReturnsDefaultGoalAndNoTracksOrCvs()
  {
    var context = await service.GetAsync();

    Assert.Null(context.Goal.Role);
    Assert.Empty(context.Goal.Locations);
    Assert.Empty(context.Goal.Platforms);
    Assert.Empty(context.Goal.Engines);
    Assert.Null(context.Goal.Industries);
    Assert.Null(context.Goal.MustHave);
    Assert.Equal(SearchGoalDefaults.WeeklyApplicationTarget, context.Goal.WeeklyApplicationTarget);
    Assert.Null(context.Goal.Deadline);
    Assert.Null(context.Goal.DesiredMonthlyIncome);
    Assert.Null(context.Goal.IncomeCurrency);
    Assert.Empty(context.Tracks);
    Assert.Empty(context.Cvs);
  }

  [Fact]
  public async Task GetAsync_GoalWithRole_ReturnsRoleName()
  {
    var role = await Catalogs().CreateAsync(CatalogKind.Role, new CatalogInput("Gameplay Engineer"));
    await UpdateGoalAsync(roleId: role.Id);

    var context = await service.GetAsync();

    Assert.Equal("Gameplay Engineer", context.Goal.Role);
  }

  [Fact]
  public async Task GetAsync_GoalLocations_ReturnsNamesOrderedCaseInsensitively()
  {
    var catalogs = Catalogs();
    var cairo = await catalogs.CreateAsync(CatalogKind.Location, new CatalogInput("Cairo"));
    var amsterdam = await catalogs.CreateAsync(CatalogKind.Location, new CatalogInput("amsterdam"));
    var berlin = await catalogs.CreateAsync(CatalogKind.Location, new CatalogInput("Berlin"));
    await UpdateGoalAsync(locationIds: [cairo.Id, amsterdam.Id, berlin.Id]);

    var context = await service.GetAsync();

    Assert.Equal(["amsterdam", "Berlin", "Cairo"], context.Goal.Locations);
  }

  [Fact]
  public async Task GetAsync_GoalPlatforms_ReturnsNamesOrderedCaseInsensitively()
  {
    var catalogs = Catalogs();
    var zeta = await catalogs.CreateAsync(CatalogKind.Platform, new CatalogInput("Zeta Box"));
    var alpha = await catalogs.CreateAsync(CatalogKind.Platform, new CatalogInput("alpha Deck"));
    var mid = await catalogs.CreateAsync(CatalogKind.Platform, new CatalogInput("Midway"));
    await UpdateGoalAsync(platformIds: [zeta.Id, alpha.Id, mid.Id]);

    var context = await service.GetAsync();

    Assert.Equal(["alpha Deck", "Midway", "Zeta Box"], context.Goal.Platforms);
  }

  [Fact]
  public async Task GetAsync_GoalEngines_ReturnsNamesOrderedCaseInsensitively()
  {
    var catalogs = Catalogs();
    var zeta = await catalogs.CreateAsync(CatalogKind.Engine, new CatalogInput("Zeta Engine"));
    var alpha = await catalogs.CreateAsync(CatalogKind.Engine, new CatalogInput("alpha Engine"));
    var mid = await catalogs.CreateAsync(CatalogKind.Engine, new CatalogInput("Midway Engine"));
    await UpdateGoalAsync(engineIds: [zeta.Id, alpha.Id, mid.Id]);

    var context = await service.GetAsync();

    Assert.Equal(["alpha Engine", "Midway Engine", "Zeta Engine"], context.Goal.Engines);
  }

  [Fact]
  public async Task GetAsync_GoalScalarFields_AreReturnedAsStored()
  {
    await UpdateGoalAsync(
      industries: "Games, Simulation",
      mustHave: "Remote, no crunch",
      weeklyApplicationTarget: 7,
      deadline: new DateOnly(2027, 3, 1),
      desiredMonthlyIncome: 6500,
      incomeCurrency: "usd");

    var goal = (await service.GetAsync()).Goal;

    Assert.Equal("Games, Simulation", goal.Industries);
    Assert.Equal("Remote, no crunch", goal.MustHave);
    Assert.Equal(7, goal.WeeklyApplicationTarget);
    Assert.Equal(new DateOnly(2027, 3, 1), goal.Deadline);
    Assert.Equal(6500, goal.DesiredMonthlyIncome);
    Assert.Equal("USD", goal.IncomeCurrency);
  }

  [Fact]
  public async Task GetAsync_Tracks_ReturnsOnlyActiveAndExpanded()
  {
    await CreateTrackAsync("Draft track", TrackStatus.Draft);
    await CreateTrackAsync("Active track", TrackStatus.Active);
    await CreateTrackAsync("Expanded track", TrackStatus.Expanded);
    await CreateTrackAsync("Paused track", TrackStatus.Paused);
    await CreateTrackAsync("Disabled track", TrackStatus.Disabled);

    var tracks = (await service.GetAsync()).Tracks;

    Assert.Equal(["Active track", "Expanded track"], tracks.Select(t => t.Name));
    Assert.Equal([TrackStatus.Active, TrackStatus.Expanded], tracks.Select(t => t.Status));
  }

  [Fact]
  public async Task GetAsync_OnlyInactiveTracks_ReturnsEmptyTracks()
  {
    await CreateTrackAsync("Draft track", TrackStatus.Draft);
    await CreateTrackAsync("Paused track", TrackStatus.Paused);

    var context = await service.GetAsync();

    Assert.Empty(context.Tracks);
  }

  [Fact]
  public async Task GetAsync_Tracks_AreOrderedByNameCaseInsensitively()
  {
    await CreateTrackAsync("charlie", TrackStatus.Active);
    await CreateTrackAsync("Alpha", TrackStatus.Expanded);
    await CreateTrackAsync("Bravo", TrackStatus.Active);

    var tracks = (await service.GetAsync()).Tracks;

    Assert.Equal(["Alpha", "Bravo", "charlie"], tracks.Select(t => t.Name));
  }

  [Fact]
  public async Task GetAsync_Track_ReturnsRoleNameLanguageCodePositioningAndId()
  {
    var created = await CreateTrackAsync(
      "Unity EN",
      TrackStatus.Active,
      roleId: SeedData.UnrealDeveloperRoleId,
      languageId: SeedData.EnglishLanguageId,
      positioning: "Senior gameplay programmer");

    var track = Assert.Single((await service.GetAsync()).Tracks);

    Assert.Equal(created.Id, track.Id);
    Assert.Equal("Unity EN", track.Name);
    Assert.Equal((await RoleNameAsync(SeedData.UnrealDeveloperRoleId)), track.Role);
    Assert.Equal("en", track.Language);
    Assert.Equal("Senior gameplay programmer", track.Positioning);
    Assert.Equal(TrackStatus.Active, track.Status);
  }

  [Fact]
  public async Task GetAsync_TrackWithAdditionalRoles_ReturnsTheirNamesOrderedCaseInsensitively()
  {
    var catalogs = Catalogs();
    var zeta = await catalogs.CreateAsync(CatalogKind.Role, new CatalogInput("Zeta Artist"));
    var alpha = await catalogs.CreateAsync(CatalogKind.Role, new CatalogInput("alpha Artist"));
    var mid = await catalogs.CreateAsync(CatalogKind.Role, new CatalogInput("Midway Artist"));
    await CreateTrackAsync("Multi", TrackStatus.Active, additionalRoleIds: [zeta.Id, alpha.Id, mid.Id]);

    var track = Assert.Single((await service.GetAsync()).Tracks);

    Assert.Equal(["alpha Artist", "Midway Artist", "Zeta Artist"], track.AdditionalRoles);
    Assert.Equal(await RoleNameAsync(SeedData.UnityDeveloperRoleId), track.Role);
  }

  [Fact]
  public async Task GetAsync_SeveralTracks_ReturnsEachTracksOwnAdditionalRoles()
  {
    await CreateTrackAsync("Alpha", TrackStatus.Active, additionalRoleIds: [SeedData.UnrealDeveloperRoleId]);
    await CreateTrackAsync("Bravo", TrackStatus.Active);

    var tracks = (await service.GetAsync()).Tracks;

    Assert.Equal([await RoleNameAsync(SeedData.UnrealDeveloperRoleId)], tracks[0].AdditionalRoles);
    Assert.Empty(tracks[1].AdditionalRoles);
  }

  [Fact]
  public async Task GetAsync_TrackWithoutPositioning_ReturnsNullPositioning()
  {
    await CreateTrackAsync("No positioning", TrackStatus.Active);

    var track = Assert.Single((await service.GetAsync()).Tracks);

    Assert.Null(track.Positioning);
  }

  [Fact]
  public async Task GetAsync_TrackLocations_ReturnsNamesOrderedCaseInsensitively()
  {
    var catalogs = Catalogs();
    var cairo = await catalogs.CreateAsync(CatalogKind.Location, new CatalogInput("Cairo"));
    var amsterdam = await catalogs.CreateAsync(CatalogKind.Location, new CatalogInput("amsterdam"));
    var berlin = await catalogs.CreateAsync(CatalogKind.Location, new CatalogInput("Berlin"));
    await CreateTrackAsync("Located", TrackStatus.Active, locationIds: [cairo.Id, amsterdam.Id, berlin.Id]);

    var track = Assert.Single((await service.GetAsync()).Tracks);

    Assert.Equal(["amsterdam", "Berlin", "Cairo"], track.Locations);
  }

  [Fact]
  public async Task GetAsync_TrackWithoutLocations_ReturnsEmptyLocations()
  {
    await CreateTrackAsync("Anywhere", TrackStatus.Active);

    var track = Assert.Single((await service.GetAsync()).Tracks);

    Assert.Empty(track.Locations);
  }

  [Theory]
  [InlineData(WorkFormat.Remote, new[] { "Remote" })]
  [InlineData(WorkFormat.Hybrid, new[] { "Hybrid" })]
  [InlineData(WorkFormat.OnSite, new[] { "OnSite" })]
  [InlineData(WorkFormat.Relocation, new[] { "Relocation" })]
  [InlineData(WorkFormat.Remote | WorkFormat.Relocation, new[] { "Remote", "Relocation" })]
  [InlineData(WorkFormat.Hybrid | WorkFormat.OnSite, new[] { "Hybrid", "OnSite" })]
  [InlineData(WorkFormat.Remote | WorkFormat.Hybrid | WorkFormat.OnSite | WorkFormat.Relocation, new[] { "Remote", "Hybrid", "OnSite", "Relocation" })]
  public async Task GetAsync_TrackWorkFormat_ReturnsNamesOfSetFlagsInEnumOrder(WorkFormat workFormat, string[] expected)
  {
    await CreateTrackAsync("Formats", TrackStatus.Active, workFormat: workFormat);

    var track = Assert.Single((await service.GetAsync()).Tracks);

    Assert.Equal(expected, track.WorkFormats);
  }

  [Fact]
  public async Task GetAsync_TrackWorkFormatNone_ReturnsEmptyListWithoutNoneName()
  {
    var created = await CreateTrackAsync("Formats", TrackStatus.Active);
    await SetWorkFormatAsync(created.Id, WorkFormat.None);

    var track = Assert.Single((await service.GetAsync()).Tracks);

    Assert.Empty(track.WorkFormats);
  }

  [Fact]
  public async Task GetAsync_TrackWithPrimaryCv_ReturnsCvIdAndName()
  {
    var cv = await CreateCvAsync("Primary CV");
    await CreateTrackAsync("With CV", TrackStatus.Active, primaryCvDocumentId: cv.Id);

    var track = Assert.Single((await service.GetAsync()).Tracks);

    Assert.Equal(cv.Id, track.PrimaryCvDocumentId);
    Assert.Equal("Primary CV", track.PrimaryCvName);
  }

  [Fact]
  public async Task GetAsync_TrackWithoutPrimaryCv_ReturnsNullIdAndName()
  {
    await CreateCvAsync("Unused CV");
    await CreateTrackAsync("Without CV", TrackStatus.Active);

    var track = Assert.Single((await service.GetAsync()).Tracks);

    Assert.Null(track.PrimaryCvDocumentId);
    Assert.Null(track.PrimaryCvName);
  }

  [Fact]
  public async Task GetAsync_Cvs_AreOrderedByNameCaseInsensitivelyWithLanguageCode()
  {
    var charlie = await CreateCvAsync("charlie", SeedData.RussianLanguageId);
    var alpha = await CreateCvAsync("Alpha", SeedData.EnglishLanguageId);
    var bravo = await CreateCvAsync("Bravo", SeedData.EnglishLanguageId);

    var cvs = (await service.GetAsync()).Cvs;

    Assert.Equal(["Alpha", "Bravo", "charlie"], cvs.Select(c => c.Name));
    Assert.Equal([alpha.Id, bravo.Id, charlie.Id], cvs.Select(c => c.Id));
    Assert.Equal(["en", "en", "ru"], cvs.Select(c => c.Language));
  }

  [Fact]
  public async Task GetAsync_CvVersions_AreNewestFirstWithFileNameCommentAndCreatedAt()
  {
    var cv = await CreateCvAsync("Main CV", fileName: "v1.pdf", comment: "first");
    clock.UtcNow = Start.AddDays(1);
    await AddVersionAsync(cv.Id, "v2.pdf", "second");
    clock.UtcNow = Start.AddDays(2);
    var details = await AddVersionAsync(cv.Id, "v3.pdf", null);

    var summary = Assert.Single((await service.GetAsync()).Cvs);

    Assert.Equal(["v3.pdf", "v2.pdf", "v1.pdf"], summary.Versions.Select(v => v.FileName));
    Assert.Equal([null, "second", "first"], summary.Versions.Select(v => v.Comment));
    Assert.Equal([Start.AddDays(2), Start.AddDays(1), Start], summary.Versions.Select(v => v.CreatedAt));
    Assert.Equal(details.Versions.Select(v => v.Id).Order(), summary.Versions.Select(v => v.Id).Order());
  }

  [Fact]
  public async Task GetAsync_CvWithSingleVersion_ReturnsThatVersion()
  {
    await CreateCvAsync("Single", fileName: "only.pdf", comment: "note");

    var summary = Assert.Single((await service.GetAsync()).Cvs);

    var version = Assert.Single(summary.Versions);
    Assert.Equal("only.pdf", version.FileName);
    Assert.Equal("note", version.Comment);
    Assert.Equal(Start, version.CreatedAt);
  }

  [Fact]
  public async Task GetAsync_AnotherProfileHasTracksAndCvs_ReturnsOnlyOwnData()
  {
    var other = await CreateProfileAsync();
    await CreateTrackAsync("Own track", TrackStatus.Active);
    await CreateCvAsync("Own CV");
    var otherCv = await CreateCvAsync("Other CV", userId: other);
    await CreateTrackAsync("Other track", TrackStatus.Active, userId: other, primaryCvDocumentId: otherCv.Id);

    var context = await service.GetAsync();

    Assert.Equal(["Own track"], context.Tracks.Select(t => t.Name));
    Assert.Equal(["Own CV"], context.Cvs.Select(c => c.Name));
  }

  [Fact]
  public async Task GetAsync_ForAnotherProfile_ReturnsThatProfilesDataOnly()
  {
    var other = await CreateProfileAsync();
    await CreateTrackAsync("Own track", TrackStatus.Active);
    await CreateCvAsync("Own CV");
    var otherCv = await CreateCvAsync("Other CV", userId: other);
    await CreateTrackAsync("Other track", TrackStatus.Active, userId: other, primaryCvDocumentId: otherCv.Id);

    var context = await TestDbContextFactory.CreateSearchContextService(database, other).GetAsync();

    var track = Assert.Single(context.Tracks);
    Assert.Equal("Other track", track.Name);
    Assert.Equal("Other CV", track.PrimaryCvName);
    Assert.Equal(["Other CV"], context.Cvs.Select(c => c.Name));
  }

  [Fact]
  public async Task GetAsync_AnotherProfileGoal_IsNotReturned()
  {
    var other = await CreateProfileAsync();
    var role = await Catalogs().CreateAsync(CatalogKind.Role, new CatalogInput("Other Role"));
    await TestDbContextFactory.CreateSearchGoalService(database, other).UpdateAsync(GoalInput(roleId: role.Id, mustHave: "Other must have"));

    var goal = (await service.GetAsync()).Goal;

    Assert.Null(goal.Role);
    Assert.Null(goal.MustHave);
  }

  [Fact]
  public async Task GetAsync_NoCoverLetterInstructions_ReturnsNull()
  {
    var context = await service.GetAsync();

    Assert.Null(context.CoverLetterInstructions);
  }

  [Fact]
  public async Task GetAsync_CoverLetterInstructionsSet_ReturnsThem()
  {
    await SetCoverLetterInstructionsAsync(SeedData.OwnerId, "Keep it short.");

    var context = await service.GetAsync();

    Assert.Equal("Keep it short.", context.CoverLetterInstructions);
  }

  [Fact]
  public async Task GetAsync_OnlyAnotherProfileHasCoverLetterInstructions_ReturnsNull()
  {
    var other = await CreateProfileAsync();
    await SetCoverLetterInstructionsAsync(other, "Other instructions");

    var context = await service.GetAsync();

    Assert.Null(context.CoverLetterInstructions);
  }

  [Fact]
  public async Task GetAsync_BothProfilesHaveCoverLetterInstructions_EachGetsItsOwn()
  {
    var other = await CreateProfileAsync();
    await SetCoverLetterInstructionsAsync(SeedData.OwnerId, "Own instructions");
    await SetCoverLetterInstructionsAsync(other, "Other instructions");

    var own = await service.GetAsync();
    var others = await TestDbContextFactory.CreateSearchContextService(database, other).GetAsync();

    Assert.Equal("Own instructions", own.CoverLetterInstructions);
    Assert.Equal("Other instructions", others.CoverLetterInstructions);
  }

  [Fact]
  public async Task GetAsync_TrackLocationInHierarchy_ReturnsSelfAncestorsAndDescendantsSortedWithoutSiblings()
  {
    var hierarchy = await CreateHierarchyAsync();
    await CreateTrackAsync("Located", TrackStatus.Active, locationIds: [hierarchy.Serbia]);

    var track = Assert.Single((await service.GetAsync()).Tracks);

    Assert.Equal(["balkans", "Belgrade", "Europe", "Serbia"], track.FittingLocations);
    Assert.Equal(["Serbia"], track.Locations);
  }

  [Fact]
  public async Task GetAsync_GoalLocationInHierarchy_ReturnsSelfAncestorsAndDescendantsSortedWithoutSiblings()
  {
    var hierarchy = await CreateHierarchyAsync();
    await UpdateGoalAsync(locationIds: [hierarchy.Serbia]);

    var goal = (await service.GetAsync()).Goal;

    Assert.Equal(["balkans", "Belgrade", "Europe", "Serbia"], goal.FittingLocations);
    Assert.Equal(["Serbia"], goal.Locations);
  }

  [Fact]
  public async Task GetAsync_SeveralTracks_ReturnsEachTracksOwnFittingLocations()
  {
    var hierarchy = await CreateHierarchyAsync();
    await CreateTrackAsync("Alpha", TrackStatus.Active, locationIds: [hierarchy.Belgrade]);
    await CreateTrackAsync("Bravo", TrackStatus.Active, locationIds: [hierarchy.Croatia]);

    var tracks = (await service.GetAsync()).Tracks;

    Assert.Equal(["balkans", "Belgrade", "Europe", "Serbia"], tracks[0].FittingLocations);
    Assert.Equal(["balkans", "Croatia", "Europe"], tracks[1].FittingLocations);
  }

  [Fact]
  public async Task GetAsync_LocationsWithoutHierarchy_FittingLocationsAreTheListedOnes()
  {
    await CreateTrackAsync("Located", TrackStatus.Active, locationIds: [SeedData.UsaLocationId, SeedData.EuLocationId]);
    await UpdateGoalAsync(locationIds: [SeedData.UsaLocationId]);

    var context = await service.GetAsync();

    Assert.Equal(["EU", "USA"], Assert.Single(context.Tracks).FittingLocations);
    Assert.Equal(["USA"], context.Goal.FittingLocations);
  }

  [Fact]
  public async Task GetAsync_NoLocations_ReturnsEmptyFittingLocations()
  {
    await CreateHierarchyAsync();
    await CreateTrackAsync("Anywhere", TrackStatus.Active);

    var context = await service.GetAsync();

    Assert.Empty(Assert.Single(context.Tracks).FittingLocations);
    Assert.Empty(context.Goal.FittingLocations);
  }

  public async Task InitializeAsync()
  {
    database = await SqliteTestDatabase.CreateAsync();
    service = TestDbContextFactory.CreateSearchContextService(database, SeedData.OwnerId);
  }

  public async Task DisposeAsync()
  {
    await database.DisposeAsync();
  }

  private static SearchGoalInput GoalInput(
    Guid? roleId = null,
    IReadOnlyList<Guid>? locationIds = null,
    IReadOnlyList<Guid>? platformIds = null,
    IReadOnlyList<Guid>? engineIds = null,
    string? industries = null,
    string? mustHave = null,
    int weeklyApplicationTarget = 10,
    DateOnly? deadline = null,
    long? desiredMonthlyIncome = null,
    string? incomeCurrency = null)
  {
    return new SearchGoalInput(
      roleId,
      locationIds ?? [],
      platformIds ?? [],
      engineIds ?? [],
      industries,
      mustHave,
      weeklyApplicationTarget,
      deadline,
      desiredMonthlyIncome,
      incomeCurrency,
      SearchGoalDefaults.MarketThresholdPerWeek,
      SearchGoalDefaults.ConversionThresholdPermille,
      SearchGoalDefaults.MinSampleSize,
      SearchGoalDefaults.MaturationDays,
      SearchGoalDefaults.WellBeingThreshold);
  }

  private async Task UpdateGoalAsync(
    Guid? roleId = null,
    IReadOnlyList<Guid>? locationIds = null,
    IReadOnlyList<Guid>? platformIds = null,
    IReadOnlyList<Guid>? engineIds = null,
    string? industries = null,
    string? mustHave = null,
    int weeklyApplicationTarget = 10,
    DateOnly? deadline = null,
    long? desiredMonthlyIncome = null,
    string? incomeCurrency = null)
  {
    var goals = TestDbContextFactory.CreateSearchGoalService(database, SeedData.OwnerId);
    await goals.UpdateAsync(GoalInput(
      roleId,
      locationIds,
      platformIds,
      engineIds,
      industries,
      mustHave,
      weeklyApplicationTarget,
      deadline,
      desiredMonthlyIncome,
      incomeCurrency));
  }

  // Europe > balkans > Croatia, Serbia > Belgrade
  private async Task<(Guid Serbia, Guid Belgrade, Guid Croatia)> CreateHierarchyAsync()
  {
    var europe = await CreateLocationAsync("Europe");
    var balkans = await CreateLocationAsync("balkans", europe);
    var croatia = await CreateLocationAsync("Croatia", balkans);
    await Catalogs().UpdateLocationAsync(SeedData.SerbiaLocationId, "Serbia", null, null, [balkans]);
    var belgrade = await CreateLocationAsync("Belgrade", SeedData.SerbiaLocationId);
    return (SeedData.SerbiaLocationId, belgrade, croatia);
  }

  private async Task<Guid> CreateLocationAsync(string name, params Guid[] parentIds)
  {
    var created = await Catalogs().CreateAsync(CatalogKind.Location, new CatalogInput(name));
    await Catalogs().UpdateLocationAsync(created.Id, name, null, null, parentIds);
    return created.Id;
  }

  private CatalogService Catalogs()
  {
    return TestDbContextFactory.CreateCatalogService(database, SeedData.OwnerId);
  }

  private async Task<string> RoleNameAsync(Guid roleId)
  {
    await using var context = database.CreateContext(SeedData.OwnerId);
    return await context.Roles.Where(r => r.Id == roleId).Select(r => r.Name).SingleAsync();
  }

  private async Task SetCoverLetterInstructionsAsync(Guid userId, string text)
  {
    await using var context = database.CreateContext(userId);
    var user = await context.Users.SingleAsync(u => u.Id == userId);
    user.CoverLetterInstructions = text;
    await context.SaveChangesAsync();
  }

  private async Task<Guid> CreateProfileAsync()
  {
    var users = TestDbContextFactory.CreateUserService(database, SeedData.OwnerId, clock);
    var profile = await users.CreateAsync(new UserInput("Second", "#26a69a"));
    return profile.Id;
  }

  private async Task<TrackDetails> CreateTrackAsync(
    string name,
    TrackStatus status,
    Guid? userId = null,
    Guid? roleId = null,
    Guid? languageId = null,
    IReadOnlyList<Guid>? locationIds = null,
    WorkFormat workFormat = WorkFormat.Remote,
    string? positioning = null,
    Guid? primaryCvDocumentId = null,
    IReadOnlyList<Guid>? additionalRoleIds = null)
  {
    var owner = userId ?? SeedData.OwnerId;
    var tracks = TestDbContextFactory.CreateTrackService(database, owner, clock);
    var created = await tracks.CreateAsync(new TrackInput(
      name,
      roleId ?? SeedData.UnityDeveloperRoleId,
      locationIds ?? [],
      [],
      [],
      [],
      [],
      [],
      workFormat,
      languageId ?? SeedData.RussianLanguageId,
      positioning,
      primaryCvDocumentId,
      status is TrackStatus.Expanded or TrackStatus.Disabled ? TrackStatus.Draft : status,
      additionalRoleIds ?? []));

    if (status is TrackStatus.Expanded or TrackStatus.Disabled)
    {
      await using var context = database.CreateContext(owner);
      var stored = await context.Tracks.SingleAsync(t => t.Id == created.Id);
      stored.Status = status;
      await context.SaveChangesAsync();
    }

    return created;
  }

  private async Task SetWorkFormatAsync(Guid trackId, WorkFormat workFormat)
  {
    await using var context = database.CreateContext(SeedData.OwnerId);
    var stored = await context.Tracks.SingleAsync(t => t.Id == trackId);
    stored.WorkFormat = workFormat;
    await context.SaveChangesAsync();
  }

  private CvService CvsFor(Guid userId)
  {
    return TestDbContextFactory.CreateCvService(database, userId, storage, clock, new CvOptions { MaxFileSizeMb = 5 });
  }

  private static CvUpload Upload(string fileName, string? comment)
  {
    return new CvUpload(fileName, PdfBytes.Length, () => new MemoryStream(PdfBytes), comment);
  }

  private async Task<CvDetails> CreateCvAsync(
    string name,
    Guid? languageId = null,
    Guid? userId = null,
    string fileName = "cv.pdf",
    string? comment = null)
  {
    var cvs = CvsFor(userId ?? SeedData.OwnerId);
    return await cvs.CreateAsync(
      new CvInput(name, languageId ?? SeedData.EnglishLanguageId, []),
      Upload(fileName, comment));
  }

  private async Task<CvDetails> AddVersionAsync(Guid cvDocumentId, string fileName, string? comment)
  {
    return await CvsFor(SeedData.OwnerId).AddVersionAsync(cvDocumentId, Upload(fileName, comment));
  }
}
