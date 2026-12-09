using Karajob.Application.Common;
using Karajob.Application.Companies;
using Karajob.Application.JobBoards;
using Karajob.Application.Users;
using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Domain.Companies;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Vacancies;

public class VacancyReadServiceTests : VacancyServiceFixture
{
  private VacancyReadService? reads;

  private VacancyReadService Reads => reads ??= TestDbContextFactory.CreateVacancyReadService(Database, SeedData.OwnerId);

  [Fact]
  public async Task SearchAsync_NoFilters_ReturnsEveryStageNewestFirst()
  {
    var trackId = await CreateTrackAsync();
    var closed = await CreateOnBoardAsync(VacancyStage.Closed, trackId, JobUrl(1));
    Clock.UtcNow = Now.AddDays(1);
    var dismissed = await Service.CreateAsync(Input(JobUrl(2)));
    await Service.DismissAsync(dismissed.Id, new DismissInput(DismissReason.Other, null));
    Clock.UtcNow = Now.AddDays(2);
    var inbox = await Service.CreateAsync(Input(JobUrl(3)));

    var result = await Reads.SearchAsync(new VacancySearchQuery());

    Assert.Equal(3, result.Total);
    Assert.Equal([inbox.Id, dismissed.Id, closed], result.Items.Select(i => i.Id));
  }

  [Fact]
  public async Task SearchAsync_StageFilter_ReturnsOnlyThatStage()
  {
    var trackId = await CreateTrackAsync();
    var targeted = await CreateOnBoardAsync(VacancyStage.Targeted, trackId, JobUrl(1));
    await Service.CreateAsync(Input(JobUrl(2)));

    var result = await Reads.SearchAsync(new VacancySearchQuery(Stage: VacancyStage.Targeted));

    Assert.Equal(1, result.Total);
    Assert.Equal(targeted, Assert.Single(result.Items).Id);
  }

  [Fact]
  public async Task SearchAsync_TrackFilter_ReturnsVacanciesMatchedToTrack()
  {
    var wanted = await CreateTrackAsync("Wanted");
    var other = await CreateTrackAsync("Other");
    var matched = await Service.CreateAsync(Input(JobUrl(1), trackIds: [wanted, other]));
    await Service.CreateAsync(Input(JobUrl(2), trackIds: [other]));
    await Service.CreateAsync(Input(JobUrl(3)));

    var result = await Reads.SearchAsync(new VacancySearchQuery(TrackId: wanted));

    Assert.Equal(matched.Id, Assert.Single(result.Items).Id);
  }

  [Fact]
  public async Task SearchAsync_UnknownTrackId_ReturnsEmpty()
  {
    await Service.CreateAsync(Input(JobUrl(1), trackIds: [await CreateTrackAsync()]));

    var result = await Reads.SearchAsync(new VacancySearchQuery(TrackId: Guid.NewGuid()));

    Assert.Equal(0, result.Total);
    Assert.Empty(result.Items);
  }

  [Theory]
  [InlineData("FORGE ST")]
  [InlineData("xel-for")]
  [InlineData("OLD NAME")]
  public async Task SearchAsync_CompanyFilter_MatchesNameSlugOrAliasIgnoringCase(string term)
  {
    var company = await Companies.CreateAsync(
      new CompanyInput("pixel-forge", "Pixel Forge Studio", null, null, [], ["The Old Name"], []));
    var wanted = await Service.CreateAsync(Input(JobUrl(1), companyId: company.Id));
    await Service.CreateAsync(Input(JobUrl(2), companyId: await CreateCompanyAsync("another")));
    await Service.CreateAsync(Input(JobUrl(3)));

    var result = await Reads.SearchAsync(new VacancySearchQuery(Company: term));

    Assert.Equal(wanted.Id, Assert.Single(result.Items).Id);
  }

  [Fact]
  public async Task SearchAsync_CompanyFilterMatchingOnlyDomain_ReturnsEmpty()
  {
    var company = await Companies.CreateAsync(
      new CompanyInput("pixel-forge", "Pixel Forge", null, null, ["hidden-domain.example"], [], []));
    await Service.CreateAsync(Input(companyId: company.Id));

    var result = await Reads.SearchAsync(new VacancySearchQuery(Company: "hidden-domain"));

    Assert.Empty(result.Items);
  }

  [Theory]
  [InlineData("gameplay prog")]
  [InlineData("UNREAL DEV")]
  [InlineData("pixel for")]
  public async Task SearchAsync_TextFilter_MatchesTitleRoleOrCompanyNameIgnoringCase(string term)
  {
    var company = await Companies.CreateAsync(new CompanyInput("pf", "Pixel Forge", null, null, [], [], []));
    var wanted = await Service.CreateAsync(Input(
      JobUrl(1), title: "Gameplay Programmer", roleId: SeedData.UnrealDeveloperRoleId, companyId: company.Id));
    await Service.CreateAsync(Input(JobUrl(2), title: "Artist", roleId: SeedData.UnityDeveloperRoleId));

    var result = await Reads.SearchAsync(new VacancySearchQuery(Text: term));

    Assert.Equal(wanted.Id, Assert.Single(result.Items).Id);
  }

  [Theory]
  [InlineData("secret-url")]
  [InlineData("secret-description")]
  [InlineData("secret-notes")]
  public async Task SearchAsync_TextOnlyInUrlDescriptionOrNotes_ReturnsEmpty(string term)
  {
    await Service.CreateAsync(Input(
      "https://example.com/jobs/secret-url", title: "Developer", description: "secret-description", notes: "secret-notes"));

    var result = await Reads.SearchAsync(new VacancySearchQuery(Text: term));

    Assert.Equal(0, result.Total);
    Assert.Empty(result.Items);
  }

  [Fact]
  public async Task SearchAsync_CyrillicTerms_MatchIgnoringCase()
  {
    var company = await Companies.CreateAsync(new CompanyInput("lesta-igry", "Леста Игры", null, null, [], [], []));
    var wanted = await Service.CreateAsync(Input(JobUrl(1), title: "Разработчик игр", companyId: company.Id));
    await Service.CreateAsync(Input(JobUrl(2), title: "Художник"));

    var byText = await Reads.SearchAsync(new VacancySearchQuery(Text: "РАЗРАБОТ"));
    var byCompany = await Reads.SearchAsync(new VacancySearchQuery(Company: "лЕСТА"));

    Assert.Equal(wanted.Id, Assert.Single(byText.Items).Id);
    Assert.Equal(wanted.Id, Assert.Single(byCompany.Items).Id);
  }

  [Fact]
  public async Task SearchAsync_SeveralFilters_CombinesThemWithAnd()
  {
    var trackId = await CreateTrackAsync();
    var companyId = await CreateCompanyAsync();
    var wanted = await Service.CreateAsync(Input(JobUrl(1), title: "Gameplay", companyId: companyId, trackIds: [trackId]));
    await Service.CreateAsync(Input(JobUrl(2), title: "Gameplay", companyId: companyId));
    await Service.CreateAsync(Input(JobUrl(3), title: "Gameplay", trackIds: [trackId]));
    await Service.CreateAsync(Input(JobUrl(4), title: "Artist", companyId: companyId, trackIds: [trackId]));

    var result = await Reads.SearchAsync(
      new VacancySearchQuery(VacancyStage.Inbox, trackId, "pixel", "gameplay"));

    Assert.Equal(1, result.Total);
    Assert.Equal(wanted.Id, Assert.Single(result.Items).Id);
  }

  [Fact]
  public async Task SearchAsync_BlankStringFilters_AreIgnored()
  {
    await Service.CreateAsync(Input());

    var result = await Reads.SearchAsync(new VacancySearchQuery(Company: "  ", Text: ""));

    Assert.Single(result.Items);
  }

  [Fact]
  public async Task SearchAsync_DefaultLimit_ReturnsFiftyAndCountsAll()
  {
    await SeedVacanciesAsync(51);

    var result = await Reads.SearchAsync(new VacancySearchQuery());

    Assert.Equal(51, result.Total);
    Assert.Equal(50, result.Items.Count);
  }

  [Fact]
  public async Task SearchAsync_ExplicitLimit_ReturnsNewestAndCountsAllMatches()
  {
    await SeedVacanciesAsync(3);

    var result = await Reads.SearchAsync(new VacancySearchQuery(Limit: 1));

    Assert.Equal(3, result.Total);
    Assert.Equal(JobUrl(3), Assert.Single(result.Items).Url);
  }

  [Theory]
  [InlineData(1)]
  [InlineData(200)]
  public async Task SearchAsync_LimitAtBoundary_IsAccepted(int limit)
  {
    await SeedVacanciesAsync(1);

    var result = await Reads.SearchAsync(new VacancySearchQuery(Limit: limit));

    Assert.Single(result.Items);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(-1)]
  [InlineData(201)]
  public async Task SearchAsync_LimitOutOfRange_ThrowsValidationFailedWithMessage(int limit)
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Reads.SearchAsync(new VacancySearchQuery(Limit: limit)));

    Assert.False(string.IsNullOrWhiteSpace(exception.Message));
  }

  [Fact]
  public async Task SearchAsync_Item_CarriesCompanyRoleAndMatchedTracksWithScores()
  {
    var trackId = await CreateTrackAsync("Unity EU");
    var vacancy = await Service.CreateAsync(Input(
      title: "Gameplay", companyId: await CreateCompanyAsync(), roleId: SeedData.UnityDeveloperRoleId));
    await MutateAsync(vacancy.Id, v => v.SetMatch(trackId, 80, null, MatchAuthor.Ai));

    var item = Assert.Single((await Reads.SearchAsync(new VacancySearchQuery())).Items);

    Assert.Equal(DefaultUrl, item.Url);
    Assert.Equal("Gameplay", item.Title);
    Assert.Equal("pixel-forge", item.CompanyName);
    Assert.Equal("Unity Developer", item.Role);
    Assert.Equal(VacancyStage.Inbox, item.Stage);
    Assert.Equal(VacancySource.Manual, item.Source);
    Assert.Equal(Now, item.DiscoveredAt);
    Assert.Equal(new VacancyTrackRef(trackId, "Unity EU", 80), Assert.Single(item.Tracks));
  }

  [Fact]
  public async Task SearchAsync_NeverMovedVacancy_HasNoStageDateApplicationOrTracks()
  {
    await Service.CreateAsync(Input());

    var item = Assert.Single((await Reads.SearchAsync(new VacancySearchQuery())).Items);

    Assert.Null(item.StageEnteredAt);
    Assert.Null(item.AppliedAt);
    Assert.Null(item.Outcome);
    Assert.Empty(item.Tracks);
  }

  [Fact]
  public async Task SearchAsync_MovedVacancy_StageEnteredAtIsLatestStageChange()
  {
    await CreateMovedWithLaterNoteAsync();

    var item = Assert.Single((await Reads.SearchAsync(new VacancySearchQuery())).Items);

    Assert.Equal(Now.AddHours(2), item.StageEnteredAt);
  }

  [Fact]
  public async Task SearchAsync_ClosedApplication_CarriesAppliedAtAndOutcome()
  {
    await CreateOnBoardAsync(VacancyStage.Closed, await CreateTrackAsync(), outcome: ApplicationOutcome.Ghosted);

    var item = Assert.Single((await Reads.SearchAsync(new VacancySearchQuery())).Items);

    Assert.Equal(Now.AddHours(1), item.AppliedAt);
    Assert.Equal(ApplicationOutcome.Ghosted, item.Outcome);
  }

  [Fact]
  public async Task SearchAsync_AnotherProfilesVacancy_IsNeitherListedNorCounted()
  {
    var mine = await Service.CreateAsync(Input(JobUrl(1)));
    await ServiceFor(await CreateProfileAsync()).CreateAsync(Input(JobUrl(2)));

    var result = await Reads.SearchAsync(new VacancySearchQuery());

    Assert.Equal(1, result.Total);
    Assert.Equal(mine.Id, Assert.Single(result.Items).Id);
  }

  [Fact]
  public async Task SearchAsync_FiltersMatchingAnotherProfilesVacancy_ReturnOnlyOwn()
  {
    var companyId = await CreateCompanyAsync();
    var mine = await Service.CreateAsync(Input(JobUrl(1), companyId: companyId, title: "Gameplay Developer"));
    await ServiceFor(await CreateProfileAsync())
      .CreateAsync(Input(JobUrl(2), companyId: companyId, title: "Gameplay Developer"));

    var result = await Reads.SearchAsync(new VacancySearchQuery(VacancyStage.Inbox, null, "pixel", "gameplay"));

    Assert.Equal(1, result.Total);
    Assert.Equal(mine.Id, Assert.Single(result.Items).Id);
  }

  [Fact]
  public async Task FindAsync_UnknownId_ReturnsNull()
  {
    Assert.Null(await Reads.FindAsync(Guid.NewGuid()));
  }

  [Fact]
  public async Task FindAsync_AnotherProfilesVacancy_ReturnsNull()
  {
    var theirs = await ServiceFor(await CreateProfileAsync()).CreateAsync(Input());

    Assert.Null(await Reads.FindAsync(theirs.Id));
  }

  [Fact]
  public async Task FindAsync_FilledVacancy_ReturnsFieldsWithDirectoryNames()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("Game Jobs", "https://gamejobs.example", null));
    var vacancy = await Service.CreateAsync(Input(
      title: "Gameplay",
      roleId: SeedData.UnityDeveloperRoleId,
      locationId: SeedData.SerbiaLocationId,
      jobBoardId: board.Id,
      languageId: SeedData.EnglishLanguageId,
      workFormat: WorkFormat.Remote | WorkFormat.Hybrid,
      salaryMin: 3000,
      salaryMax: 4000,
      salaryCurrency: "EUR",
      platformIds: [SeedData.PcPlatformId],
      engineIds: [SeedData.UnityEngineId],
      description: "Build games",
      notes: "Ask about relocation"));
    var publishedAt = Now.AddDays(-3);
    await MutateAsync(vacancy.Id, v => v.PublishedAt = publishedAt);

    var card = await Reads.FindAsync(vacancy.Id);

    Assert.NotNull(card);
    Assert.Equal(vacancy.Id, card.Id);
    Assert.Equal(DefaultUrl, card.Url);
    Assert.Equal("Gameplay", card.Title);
    Assert.Equal(VacancyStage.Inbox, card.Stage);
    Assert.Equal(VacancySource.Manual, card.Source);
    Assert.Null(card.DismissReason);
    Assert.Equal(Now, card.DiscoveredAt);
    Assert.Equal(publishedAt, card.PublishedAt);
    Assert.Equal("Unity Developer", card.Role);
    Assert.Equal("Serbia", card.Location);
    Assert.Equal("en", card.Language);
    Assert.Equal(["Hybrid", "Remote"], card.WorkFormats.Order(StringComparer.Ordinal));
    Assert.Equal(["PC"], card.Platforms);
    Assert.Equal(["Unity"], card.Engines);
    Assert.Equal("Game Jobs", card.JobBoard);
    Assert.Equal(3000, card.SalaryMin);
    Assert.Equal(4000, card.SalaryMax);
    Assert.Equal("EUR", card.SalaryCurrency);
    Assert.Equal("Build games", card.Description);
    Assert.Equal("Ask about relocation", card.Notes);
  }

  [Fact]
  public async Task FindAsync_VacancyWithCoverLetterDraft_ReturnsDraftOnCard()
  {
    var vacancy = await Service.CreateAsync(Input() with { CoverLetterDraft = "Dear team,\nDraft" });

    var card = await Reads.FindAsync(vacancy.Id);

    Assert.Equal("Dear team,\nDraft", card!.CoverLetterDraft);
  }

  [Fact]
  public async Task FindAsync_VacancyWithoutCoverLetterDraft_ReturnsNullDraft()
  {
    var vacancy = await Service.CreateAsync(Input());

    var card = await Reads.FindAsync(vacancy.Id);

    Assert.Null(card!.CoverLetterDraft);
  }

  [Fact]
  public async Task FindAsync_AppliedVacancy_ReturnsDraftSeparatelyFromApplicationLetter()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Targeted, trackId);
    await Service.SaveCoverLetterDraftAsync(id, "Draft text");
    await Service.ApplyAsync(
      id,
      VacancyStage.Targeted,
      new ApplyInput(trackId, cvVersionId, ApplicationChannel.Website, Now, "Sent text"));

    var card = await Reads.FindAsync(id);

    Assert.NotNull(card);
    Assert.Equal("Draft text", card.CoverLetterDraft);
    Assert.Equal("Sent text", card.Application!.CoverLetter);
  }

  [Fact]
  public async Task FindAsync_BareVacancy_ReturnsEmptyListsAndNoCompanyOrApplication()
  {
    var vacancy = await Service.CreateAsync(Input());

    var card = await Reads.FindAsync(vacancy.Id);

    Assert.NotNull(card);
    Assert.Empty(card.WorkFormats);
    Assert.Empty(card.Platforms);
    Assert.Empty(card.Engines);
    Assert.Empty(card.Matches);
    Assert.Empty(card.Timeline);
    Assert.Null(card.Role);
    Assert.Null(card.Location);
    Assert.Null(card.Language);
    Assert.Null(card.JobBoard);
    Assert.Null(card.Application);
    Assert.Null(card.Company);
  }

  [Fact]
  public async Task FindAsync_DismissedVacancy_ReturnsDismissReason()
  {
    var vacancy = await Service.CreateAsync(Input());
    await Service.DismissAsync(vacancy.Id, new DismissInput(DismissReason.WrongStack, null));

    var card = await Reads.FindAsync(vacancy.Id);

    Assert.NotNull(card);
    Assert.Equal(VacancyStage.Dismissed, card.Stage);
    Assert.Equal(DismissReason.WrongStack, card.DismissReason);
  }

  [Fact]
  public async Task FindAsync_MatchedVacancy_ReturnsMatchDetails()
  {
    var trackId = await CreateTrackAsync("Unity EU");
    var vacancy = await Service.CreateAsync(Input());
    await MutateAsync(vacancy.Id, v => v.SetMatch(trackId, 75, "Same stack", MatchAuthor.Ai));

    var card = await Reads.FindAsync(vacancy.Id);

    Assert.NotNull(card);
    Assert.Equal(new VacancyMatchInfo(trackId, "Unity EU", 75, "Same stack", MatchAuthor.Ai), Assert.Single(card.Matches));
  }

  [Fact]
  public async Task FindAsync_AppliedVacancy_ReturnsApplicationWithTrackAndCvNames()
  {
    var trackId = await CreateTrackAsync("Unity EU");
    var (documentId, versionId) = await CreateCvAsync("Main CV", "main.pdf");
    var vacancy = await Service.CreateAsync(Input(trackIds: [trackId]));
    var appliedAt = Now.AddHours(2);
    await MutateAsync(vacancy.Id, v =>
    {
      v.MoveTo(VacancyStage.Targeted, Now.AddHours(1));
      v.Apply(trackId, versionId, ApplicationChannel.Referral, appliedAt, "Hello");
      v.Close(ApplicationOutcome.Offer, Now.AddHours(3));
    });

    var card = await Reads.FindAsync(vacancy.Id);

    Assert.NotNull(card);
    Assert.Equal(
      new VacancyApplicationInfo(
        trackId, "Unity EU", documentId, "Main CV", versionId, "main.pdf",
        ApplicationChannel.Referral, appliedAt, "Hello", ApplicationOutcome.Offer),
      card.Application);
  }

  [Fact]
  public async Task FindAsync_VacancyWithEvents_ReturnsTimelineNewestFirst()
  {
    var vacancyId = await CreateMovedWithLaterNoteAsync();

    var card = await Reads.FindAsync(vacancyId);

    Assert.NotNull(card);
    Assert.Equal([Now.AddHours(3), Now.AddHours(2), Now.AddHours(1)], card.Timeline.Select(e => e.OccurredAt));
    Assert.Equal(ApplicationEventType.Note, card.Timeline[0].Type);
    Assert.Equal("Pinged the recruiter", card.Timeline[0].Note);
    Assert.Equal(VacancyStage.Targeted, card.Timeline[1].FromStage);
    Assert.Equal(VacancyStage.Preparing, card.Timeline[1].ToStage);
  }

  [Fact]
  public async Task FindAsync_VacancyWithCompany_ReturnsCompanyWithNoteAndProjects()
  {
    var company = await Companies.CreateAsync(
      new CompanyInput(
        "pixel-forge",
        "Pixel Forge",
        "https://pixelforge.example",
        "Makes games",
        ["pixelforge.example"],
        ["PF Games"],
        [SeedData.SerbiaLocationId],
        "https://pixelforge.example/careers"),
      needsReview: true);
    await Companies.AddProjectAsync(
      company.Id, new ProjectInput("Starfall", "RPG", SeedData.UnityEngineId, ProjectStatus.Released, null));
    await Companies.SaveNoteAsync(company.Id, "Friendly HR", true);
    var vacancy = await Service.CreateAsync(Input(companyId: company.Id));

    var info = (await Reads.FindAsync(vacancy.Id))?.Company;

    Assert.NotNull(info);
    Assert.Equal("pixel-forge", info.Slug);
    Assert.Equal("Pixel Forge", info.Name);
    Assert.Equal(company.Website, info.Website);
    Assert.Equal(company.CareersUrl, info.CareersUrl);
    Assert.Equal("Makes games", info.Description);
    Assert.Equal(company.Domains, info.Domains);
    Assert.Equal(company.Aliases, info.Aliases);
    Assert.Equal(["Serbia"], info.Locations);
    Assert.True(info.NeedsReview);
    Assert.Equal("Friendly HR", info.Note);
    Assert.True(info.IsBlacklisted);
    var project = Assert.Single(info.Projects);
    Assert.Equal("Starfall", project.Name);
    Assert.Equal("Unity", project.EngineName);
  }

  [Fact]
  public async Task FindAsync_SharedCompanyNotedByAnotherProfile_HidesTheirNoteAndBlacklist()
  {
    var companyId = await CreateCompanyAsync();
    var otherCompanies = TestDbContextFactory.CreateCompanyService(Database, await CreateProfileAsync());
    await otherCompanies.SaveNoteAsync(companyId, "Their private note", true);
    var vacancy = await Service.CreateAsync(Input(companyId: companyId));

    var info = (await Reads.FindAsync(vacancy.Id))?.Company;

    Assert.NotNull(info);
    Assert.Null(info.Note);
    Assert.False(info.IsBlacklisted);
  }

  private static string JobUrl(int number)
  {
    return $"https://example.com/jobs/{number}";
  }

  private async Task<Guid> CreateProfileAsync()
  {
    var profile = await TestDbContextFactory.CreateUserService(Database, SeedData.OwnerId, Clock)
      .CreateAsync(new UserInput("Second", "#26a69a"));
    return profile.Id;
  }

  private async Task SeedVacanciesAsync(int count)
  {
    await using var context = Database.CreateContext(SeedData.OwnerId);
    for (var number = 1; number <= count; number++)
    {
      context.Vacancies.Add(new Vacancy(SeedData.OwnerId, JobUrl(number), VacancySource.Manual, Now.AddMinutes(number)));
    }

    await context.SaveChangesAsync();
  }

  private async Task<Guid> CreateMovedWithLaterNoteAsync()
  {
    var vacancy = await Service.CreateAsync(Input(trackIds: [await CreateTrackAsync()]));
    await MutateAsync(vacancy.Id, v =>
    {
      v.MoveTo(VacancyStage.Targeted, Now.AddHours(1));
      v.MoveTo(VacancyStage.Preparing, Now.AddHours(2));
      v.AddEvent(ApplicationEventType.Note, Now.AddHours(3), "Pinged the recruiter", TimeZoneInfo.Utc);
    });
    return vacancy.Id;
  }
}
