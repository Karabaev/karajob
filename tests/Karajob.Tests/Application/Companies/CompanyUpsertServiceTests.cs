using Karajob.Application.Common;
using Karajob.Application.Companies;
using Karajob.Application.Resources;
using Karajob.Domain.Companies;
using Karajob.Domain.JobBoards;
using Karajob.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Companies;

public class CompanyUpsertServiceTests : CompanyServiceFixture
{
  private CompanyUpsertService Upserter => UpserterFor(SeedData.OwnerId);

  [Fact]
  public async Task UpsertAsync_NewCompany_CreatesItWithGivenFieldsAndNeedsReview()
  {
    var result = await Upserter.UpsertAsync(new CompanyUpsertInput(
      "Acme Games",
      Website: "https://www.acme.com",
      Description: "Makes games",
      Aliases: ["ACME"],
      Locations: ["eu", "SERBIA"],
      CareersUrl: "https://boards.greenhouse.io/acme"));

    Assert.Equal(UpsertOutcome.Created, result.Outcome);
    Assert.Equal("acme-games", result.Slug);
    Assert.Equal("Acme Games", result.Name);
    Assert.True(result.NeedsReview);
    Assert.Empty(result.Warnings);
    var company = await FindAsync("acme-games");
    Assert.Equal(result.CompanyId, company.Id);
    Assert.Equal("https://www.acme.com", company.Website);
    Assert.Equal("Makes games", company.Description);
    Assert.Equal(["acme.com"], company.Domains);
    Assert.Equal(["acme"], company.Aliases);
    Assert.Equal(new[] { SeedData.EuLocationId, SeedData.SerbiaLocationId }.Order(), company.LocationIds.Order());
    Assert.Equal("https://boards.greenhouse.io/acme", company.CareersUrl);
    Assert.Equal(AtsProvider.Greenhouse, company.AtsProvider);
    Assert.Equal("acme", company.AtsBoardSlug);
    Assert.True(company.NeedsReview);
  }

  [Fact]
  public async Task UpsertAsync_UnknownExplicitSlugWithoutMatch_CreatesWithThatSlug()
  {
    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games", Slug: "acme"));

    Assert.Equal(UpsertOutcome.Created, result.Outcome);
    Assert.Equal("acme", result.Slug);
    Assert.NotNull(await Service.FindBySlugAsync("acme"));
  }

  [Fact]
  public async Task UpsertAsync_NameThatSlugifiesToEmptyWithoutSlug_Throws()
  {
    await Assert.ThrowsAsync<ValidationFailedException>(() => Upserter.UpsertAsync(new CompanyUpsertInput("!!!")));

    Assert.Empty(await Service.SearchAsync(null));
  }

  [Theory]
  [InlineData("not a url", null)]
  [InlineData(null, "not a url")]
  public async Task UpsertAsync_InvalidUrl_ThrowsAndCreatesNothing(string? website, string? careersUrl)
  {
    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games", Website: website, CareersUrl: careersUrl)));

    Assert.Empty(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task UpsertAsync_ExplicitExistingSlug_WinsOverDomainMatch()
  {
    await Service.CreateAsync(Input(slug: "by-domain", name: "By Domain", domains: ["shared.example"]));
    var target = await Service.CreateAsync(Input(slug: "by-slug", name: "By Slug"));

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput(
      "By Slug", Slug: "by-slug", Website: "https://shared.example", Description: "Targeted"));

    Assert.Equal(target.Id, result.CompanyId);
    Assert.Equal("Targeted", (await FindAsync("by-slug")).Description);
    Assert.Null((await FindAsync("by-domain")).Description);
  }

  [Fact]
  public async Task UpsertAsync_WebsiteDomainMatch_UpdatesThatCompanyAndKeepsItsSlug()
  {
    var existing = await Service.CreateAsync(Input(domains: ["pixelforge.example"]));

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput(
      "Pixel Forge Studios", Slug: "unknown-slug", Website: "https://www.pixelforge.example/about"));

    Assert.Equal(UpsertOutcome.Updated, result.Outcome);
    Assert.Equal(existing.Id, result.CompanyId);
    Assert.Equal("pixel-forge", result.Slug);
    Assert.Equal("Pixel Forge Studios", (await FindAsync("pixel-forge")).Name);
    Assert.Single(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task UpsertAsync_GivenDomainMatch_UpdatesThatCompany()
  {
    var existing = await Service.CreateAsync(Input(domains: ["pixelforge.example"]));

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Other Name", Domains: ["pixelforge.example"]));

    Assert.Equal(existing.Id, result.CompanyId);
    Assert.Single(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task UpsertAsync_NameMatchIgnoringCase_UpdatesCompanyWithDifferentSlug()
  {
    var existing = await Service.CreateAsync(Input(slug: "pf", name: "Pixel Forge"));

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("PIXEL FORGE", Description: "Updated"));

    Assert.Equal(existing.Id, result.CompanyId);
    Assert.Equal("pf", result.Slug);
    Assert.Single(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task UpsertAsync_NameIsKnownAlias_UpdatesCompanyAndKeepsName()
  {
    var existing = await Service.CreateAsync(Input(aliases: ["PF Studio"]));

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("PF Studio", Description: "Updated"));

    Assert.Equal(existing.Id, result.CompanyId);
    Assert.Equal("Pixel Forge", result.Name);
    Assert.Equal("Pixel Forge", (await FindAsync("pixel-forge")).Name);
  }

  [Fact]
  public async Task UpsertAsync_GivenAliasMatch_UpdatesThatCompany()
  {
    var existing = await Service.CreateAsync(Input(aliases: ["PF Studio"]));

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Unrelated", Aliases: ["PF Studio"]));

    Assert.Equal(existing.Id, result.CompanyId);
    Assert.Single(await Service.SearchAsync(null));
  }

  [Theory]
  [InlineData("Pixel Forge")]
  [InlineData("PF Studio")]
  public async Task UpsertAsync_NameOrAliasMatchWithDifferentDomain_ThrowsNamingExistingCompany(string name)
  {
    await Service.CreateAsync(Input(slug: "pf-slug", domains: ["pixelforge.example"], aliases: ["PF Studio"]));

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Upserter.UpsertAsync(new CompanyUpsertInput(name, Website: "https://other.example", Description: "Other")));

    Assert.Contains("Pixel Forge", exception.Message);
    Assert.Contains("pf-slug", exception.Message);
    Assert.Single(await Service.SearchAsync(null));
    var company = await FindAsync("pf-slug");
    Assert.Null(company.Description);
    Assert.Equal(["pixelforge.example"], company.Domains);
  }

  [Fact]
  public async Task UpsertAsync_RetryWithSlugAfterDomainConflict_UpdatesAndAddsDomain()
  {
    var existing = await Service.CreateAsync(Input(domains: ["pixelforge.example"]));

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput(
      "Pixel Forge", Slug: "pixel-forge", Website: "https://other.example"));

    Assert.Equal(UpsertOutcome.Updated, result.Outcome);
    Assert.Equal(existing.Id, result.CompanyId);
    var company = await FindAsync("pixel-forge");
    Assert.Equal("https://other.example", company.Website);
    Assert.Equal(["other.example", "pixelforge.example"], company.Domains);
  }

  [Fact]
  public async Task UpsertAsync_ProvidedValues_ReplaceOldOnesIncludingWholeLists()
  {
    await Service.CreateAsync(Input(
      website: "https://old.example",
      description: "Old",
      domains: ["old.example"],
      aliases: ["Old Alias"]) with { LocationIds = [SeedData.EuLocationId] });

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput(
      "Pixel Forge",
      Slug: "pixel-forge",
      Website: "https://new.example",
      Description: "New",
      Domains: ["extra.example"],
      Aliases: ["New Alias"],
      Locations: ["USA"]));

    Assert.Equal(UpsertOutcome.Updated, result.Outcome);
    var company = await FindAsync("pixel-forge");
    Assert.Equal("https://new.example", company.Website);
    Assert.Equal("New", company.Description);
    Assert.Equal(["extra.example", "new.example"], company.Domains);
    Assert.Equal(["new alias"], company.Aliases);
    Assert.Equal([SeedData.UsaLocationId], company.LocationIds);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task UpsertAsync_MissingValues_LeaveFieldsUntouched(bool emptyInsteadOfNull)
  {
    await Service.CreateAsync(Input(
      website: "https://pixelforge.example",
      description: "Kept",
      domains: ["pixelforge.example"],
      aliases: ["PF"]) with { LocationIds = [SeedData.EuLocationId], CareersUrl = "https://jobs.lever.co/pixel-forge" });
    var text = emptyInsteadOfNull ? string.Empty : null;
    IReadOnlyList<string>? list = emptyInsteadOfNull ? [] : null;

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Pixel Forge", text, text, text, list, list, list, text));

    Assert.Equal(UpsertOutcome.Unchanged, result.Outcome);
    var company = await FindAsync("pixel-forge");
    Assert.Equal("https://pixelforge.example", company.Website);
    Assert.Equal("Kept", company.Description);
    Assert.Equal(["pixelforge.example"], company.Domains);
    Assert.Equal(["pf"], company.Aliases);
    Assert.Equal([SeedData.EuLocationId], company.LocationIds);
    Assert.Equal("https://jobs.lever.co/pixel-forge", company.CareersUrl);
    Assert.Equal("pixel-forge", company.AtsBoardSlug);
  }

  [Fact]
  public async Task UpsertAsync_CareersUrlWithoutDetectableBoard_ReplacesUrlAndKeepsBoard()
  {
    await Service.CreateAsync(Input() with { CareersUrl = "https://jobs.lever.co/pixel-forge" });

    await Upserter.UpsertAsync(new CompanyUpsertInput("Pixel Forge", CareersUrl: "https://pixelforge.example/careers"));

    var company = await FindAsync("pixel-forge");
    Assert.Equal("https://pixelforge.example/careers", company.CareersUrl);
    Assert.Equal(AtsProvider.Lever, company.AtsProvider);
    Assert.Equal("pixel-forge", company.AtsBoardSlug);
  }

  [Fact]
  public async Task UpsertAsync_CareersUrlWithAnotherBoard_ReplacesBoard()
  {
    await Service.CreateAsync(Input() with { CareersUrl = "https://jobs.lever.co/pixel-forge" });

    await Upserter.UpsertAsync(new CompanyUpsertInput("Pixel Forge", CareersUrl: "https://boards.greenhouse.io/pixelforge"));

    var company = await FindAsync("pixel-forge");
    Assert.Equal(AtsProvider.Greenhouse, company.AtsProvider);
    Assert.Equal("pixelforge", company.AtsBoardSlug);
    Assert.Empty(company.Domains);
  }

  [Fact]
  public async Task UpsertAsync_IdenticalRepeatAfterUiSave_IsUnchangedAndStaysReviewed()
  {
    var input = new CompanyUpsertInput(
      "Acme Games", Website: "https://acme.com", Aliases: ["ACME"], Locations: ["EU"], CareersUrl: "https://boards.greenhouse.io/acme");
    await Upserter.UpsertAsync(input);
    await SaveInUiAsync("acme-games");

    var result = await Upserter.UpsertAsync(input);

    Assert.Equal(UpsertOutcome.Unchanged, result.Outcome);
    Assert.False(result.NeedsReview);
    Assert.False((await FindAsync("acme-games")).NeedsReview);
  }

  [Fact]
  public async Task UpsertAsync_IdenticalRepeatBeforeReview_ReportsStoredNeedsReview()
  {
    var input = new CompanyUpsertInput("Acme Games", Website: "https://acme.com");
    await Upserter.UpsertAsync(input);

    var result = await Upserter.UpsertAsync(input);

    Assert.Equal(UpsertOutcome.Unchanged, result.Outcome);
    Assert.True(result.NeedsReview);
  }

  [Fact]
  public async Task UpsertAsync_RealChangeAfterUiSave_SetsNeedsReviewAgain()
  {
    await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games"));
    await SaveInUiAsync("acme-games");

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games", Description: "New"));

    Assert.Equal(UpsertOutcome.Updated, result.Outcome);
    Assert.True(result.NeedsReview);
    Assert.True((await FindAsync("acme-games")).NeedsReview);
  }

  [Fact]
  public async Task UpsertAsync_UnknownLocation_WarnsWithKnownNamesAndTakesRecognizedOnes()
  {
    await Service.CreateAsync(Input() with { LocationIds = [SeedData.EuLocationId] });

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Pixel Forge", Locations: ["Narnia", "usa"]));

    var warning = Assert.Single(result.Warnings);
    Assert.Contains("Narnia", warning);
    Assert.Contains("EU", warning);
    Assert.Contains("Serbia", warning);
    Assert.Equal([SeedData.UsaLocationId], (await FindAsync("pixel-forge")).LocationIds);
  }

  [Fact]
  public async Task UpsertAsync_NoRecognizedLocation_KeepsCurrentLocations()
  {
    await Service.CreateAsync(Input() with { LocationIds = [SeedData.EuLocationId] });

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Pixel Forge", Locations: ["Narnia"]));

    Assert.NotEmpty(result.Warnings);
    Assert.Equal([SeedData.EuLocationId], (await FindAsync("pixel-forge")).LocationIds);
  }

  [Theory]
  [InlineData("linkedin.com")]
  [InlineData("indeed.com")]
  [InlineData("glassdoor.com")]
  [InlineData("hh.ru")]
  [InlineData("greenhouse.io")]
  [InlineData("lever.co")]
  [InlineData("ashbyhq.com")]
  [InlineData("workable.com")]
  [InlineData("smartrecruiters.com")]
  [InlineData("rs.linkedin.com")]
  public async Task UpsertAsync_WebsiteOnJobBoardOrAtsHost_WarnsAndTakesNeitherWebsiteNorDomain(string host)
  {
    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games", Website: $"https://{host}/company/acme"));

    Assert.Equal(UpsertOutcome.Created, result.Outcome);
    Assert.Contains(result.Warnings, w => w.Contains(host));
    var company = await FindAsync("acme-games");
    Assert.Null(company.Website);
    Assert.Empty(company.Domains);
  }

  [Theory]
  [InlineData("djinni.co")]
  [InlineData("jobs.djinni.co")]
  public async Task UpsertAsync_DomainOnCatalogJobBoardHost_WarnsAndSkipsIt(string domain)
  {
    await AddJobBoardAsync("Djinni", "https://djinni.co/jobs");

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games", Domains: [domain, "acme.com"]));

    Assert.Contains(result.Warnings, w => w.Contains(domain));
    Assert.Equal(["acme.com"], (await FindAsync("acme-games")).Domains);
  }

  [Fact]
  public async Task UpsertAsync_DomainOwnedByAnotherCompany_WarnsAndSkipsIt()
  {
    await Service.CreateAsync(Input(slug: "owner", name: "Owner", domains: ["taken.example"]));
    await Service.CreateAsync(Input());

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput(
      "Pixel Forge", Slug: "pixel-forge", Domains: ["taken.example", "free.example"]));

    Assert.Contains(result.Warnings, w => w.Contains("taken.example"));
    Assert.Equal(["free.example"], (await FindAsync("pixel-forge")).Domains);
    Assert.Equal(["taken.example"], (await FindAsync("owner")).Domains);
  }

  [Fact]
  public async Task UpsertAsync_AliasOwnedByAnotherCompany_WarnsAndSkipsIt()
  {
    await Service.CreateAsync(Input(slug: "owner", name: "Owner", aliases: ["Taken Alias"]));
    await Service.CreateAsync(Input());

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput(
      "Pixel Forge", Slug: "pixel-forge", Aliases: ["Taken Alias", "Free Alias"]));

    Assert.Contains(result.Warnings, w => w.Contains("taken alias", StringComparison.OrdinalIgnoreCase));
    Assert.Equal(["free alias"], (await FindAsync("pixel-forge")).Aliases);
    Assert.Equal(["taken alias"], (await FindAsync("owner")).Aliases);
  }

  [Fact]
  public async Task UpsertAsync_BoardOwnedByAnotherCompany_WarnsAndKeepsCareersUrl()
  {
    await Service.CreateAsync(Input(slug: "owner", name: "Owner") with { CareersUrl = "https://boards.greenhouse.io/shared" });
    await Service.CreateAsync(Input() with { CareersUrl = "https://pixelforge.example/jobs" });

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput(
      "Pixel Forge", Description: "Updated", CareersUrl: "https://boards.greenhouse.io/shared"));

    Assert.Contains(result.Warnings, w => w.Contains("shared"));
    var company = await FindAsync("pixel-forge");
    Assert.Equal("Updated", company.Description);
    Assert.Equal("https://pixelforge.example/jobs", company.CareersUrl);
    Assert.Null(company.AtsProvider);
  }

  [Fact]
  public async Task UpsertAsync_CompanyCreatedByAnotherUser_IsFound()
  {
    var created = await UpserterFor(Guid.CreateVersion7()).UpsertAsync(new CompanyUpsertInput("Acme Games"));

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games"));

    Assert.Equal(created.CompanyId, result.CompanyId);
    Assert.Equal(UpsertOutcome.Unchanged, result.Outcome);
  }

  [Fact]
  public async Task AddProjectAsync_NewProject_CreatesItAndMarksCompanyForReview()
  {
    await Service.CreateAsync(Input());

    var result = await Upserter.AddProjectAsync(new CompanyProjectInput(
      "pixel-forge", "Dragon Quest", ProjectStatus.Released, "unreal engine", "RPG", "https://dragon.example"));

    Assert.Equal(UpsertOutcome.Created, result.Outcome);
    Assert.Equal("pixel-forge", result.CompanySlug);
    Assert.Equal("Dragon Quest", result.Name);
    Assert.Empty(result.Warnings);
    var company = await FindAsync("pixel-forge");
    Assert.True(company.NeedsReview);
    var project = Assert.Single(company.Projects);
    Assert.Equal(result.ProjectId, project.Id);
    Assert.Equal(ProjectStatus.Released, project.Status);
    Assert.Equal(SeedData.UnrealEngineId, project.EngineId);
    Assert.Equal("RPG", project.Genre);
    Assert.Equal("https://dragon.example", project.Url);
  }

  [Fact]
  public async Task AddProjectAsync_UnknownCompanySlug_Throws()
  {
    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Upserter.AddProjectAsync(new CompanyProjectInput("nobody", "Dragon Quest", ProjectStatus.Released)));
  }

  [Fact]
  public async Task AddProjectAsync_NewProjectWithoutStatus_ThrowsAndCreatesNothing()
  {
    await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Upserter.AddProjectAsync(new CompanyProjectInput("pixel-forge", "Dragon Quest")));

    var company = await FindAsync("pixel-forge");
    Assert.Empty(company.Projects);
    Assert.False(company.NeedsReview);
  }

  [Fact]
  public async Task AddProjectAsync_SameNameIgnoringCase_ReplacesOnlyProvidedFields()
  {
    var created = await Service.CreateAsync(Input());
    var existing = await Service.AddProjectAsync(
      created.Id, NewProject(genre: "RPG", engineId: SeedData.UnityEngineId, url: "https://dragon.example"));

    var result = await Upserter.AddProjectAsync(new CompanyProjectInput(
      "pixel-forge", "DRAGON QUEST", ProjectStatus.Released));

    Assert.Equal(UpsertOutcome.Updated, result.Outcome);
    Assert.Equal(existing.Id, result.ProjectId);
    Assert.Equal("Dragon Quest", result.Name);
    var company = await FindAsync("pixel-forge");
    Assert.True(company.NeedsReview);
    var project = Assert.Single(company.Projects);
    Assert.Equal("Dragon Quest", project.Name);
    Assert.Equal(ProjectStatus.Released, project.Status);
    Assert.Equal("RPG", project.Genre);
    Assert.Equal(SeedData.UnityEngineId, project.EngineId);
    Assert.Equal("https://dragon.example", project.Url);
  }

  [Fact]
  public async Task AddProjectAsync_IdenticalRepeatAfterUiSave_IsUnchangedAndStaysReviewed()
  {
    await Service.CreateAsync(Input());
    var input = new CompanyProjectInput("pixel-forge", "Dragon Quest", ProjectStatus.Released, "Unity");
    await Upserter.AddProjectAsync(input);
    await SaveInUiAsync("pixel-forge");

    var result = await Upserter.AddProjectAsync(input);

    Assert.Equal(UpsertOutcome.Unchanged, result.Outcome);
    var company = await FindAsync("pixel-forge");
    Assert.False(company.NeedsReview);
    Assert.Single(company.Projects);
  }

  [Fact]
  public async Task AddProjectAsync_UnknownEngineOnNewProject_WarnsAndLeavesEngineEmpty()
  {
    await Service.CreateAsync(Input());

    var result = await Upserter.AddProjectAsync(new CompanyProjectInput(
      "pixel-forge", "Dragon Quest", ProjectStatus.Released, "Frostbite"));

    Assert.Equal(UpsertOutcome.Created, result.Outcome);
    var warning = Assert.Single(result.Warnings);
    Assert.Contains("Frostbite", warning);
    Assert.Contains("Unity", warning);
    Assert.Contains("Godot", warning);
    Assert.Null(Assert.Single((await FindAsync("pixel-forge")).Projects).EngineId);
  }

  [Fact]
  public async Task AddProjectAsync_UnknownEngineOnExistingProject_KeepsEngine()
  {
    var created = await Service.CreateAsync(Input());
    await Service.AddProjectAsync(created.Id, NewProject(engineId: SeedData.UnityEngineId));

    var result = await Upserter.AddProjectAsync(new CompanyProjectInput("pixel-forge", "Dragon Quest", Engine: "Frostbite"));

    Assert.Equal(UpsertOutcome.Unchanged, result.Outcome);
    Assert.NotEmpty(result.Warnings);
    Assert.Equal(SeedData.UnityEngineId, Assert.Single((await FindAsync("pixel-forge")).Projects).EngineId);
  }

  [Theory]
  [InlineData("http://localhost:8080/jobs")]
  [InlineData("http://192.168.1.10/jobs")]
  public async Task UpsertAsync_JobBoardWithoutDomainHost_IsIgnored(string boardUrl)
  {
    await AddJobBoardAsync("Intranet", boardUrl);

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games", Website: "https://acme.com"));

    Assert.Equal(UpsertOutcome.Created, result.Outcome);
    Assert.Empty(result.Warnings);
  }

  [Fact]
  public async Task UpsertAsync_WebsiteDomainOwnedByAnotherCompany_KeepsStoredWebsite()
  {
    await Service.CreateAsync(Input(slug: "owner", name: "Owner", domains: ["taken.example"]));
    await Service.CreateAsync(Input(website: "https://pixelforge.example", domains: ["pixelforge.example"]));

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput(
      "Pixel Forge", Slug: "pixel-forge", Website: "https://taken.example"));

    Assert.Contains(result.Warnings, w => w.Contains("taken.example"));
    Assert.Equal("https://pixelforge.example", (await FindAsync("pixel-forge")).Website);
  }

  [Fact]
  public async Task UpsertAsync_NewSlugMatchingNamesake_WarnsThatSlugIsNotUsed()
  {
    await Service.CreateAsync(Input());

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Pixel Forge", Slug: "pixel-forge-games"));

    Assert.Equal("pixel-forge", result.Slug);
    Assert.Contains(result.Warnings, w => w.Contains("pixel-forge-games"));
  }

  [Fact]
  public async Task UpsertAsync_InvalidSlug_ThrowsEvenWhenNameMatches()
  {
    await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Upserter.UpsertAsync(new CompanyUpsertInput("Pixel Forge", Slug: "Foo Bar", Description: "New")));

    Assert.Null((await FindAsync("pixel-forge")).Description);
  }

  [Fact]
  public async Task UpsertAsync_NewCompanyWithLinkedInUrl_SavesIt()
  {
    await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games", LinkedInUrl: "https://WWW.LinkedIn.com/company/AcmeGames"));

    Assert.Equal("https://www.linkedin.com/company/AcmeGames", (await FindAsync("acme-games")).LinkedInUrl);
  }

  [Fact]
  public async Task UpsertAsync_AnotherLinkedInUrl_ReplacesStoredOne()
  {
    await Service.CreateAsync(Input() with { LinkedInUrl = "https://linkedin.com/company/old" });

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Pixel Forge", LinkedInUrl: "https://linkedin.com/company/new"));

    Assert.Equal(UpsertOutcome.Updated, result.Outcome);
    Assert.True(result.NeedsReview);
    Assert.Equal("https://linkedin.com/company/new", (await FindAsync("pixel-forge")).LinkedInUrl);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task UpsertAsync_OmittedOrBlankLinkedInUrl_KeepsStoredOne(string? linkedInUrl)
  {
    await Service.CreateAsync(Input() with { LinkedInUrl = "https://linkedin.com/company/pixel-forge" });

    await Upserter.UpsertAsync(new CompanyUpsertInput("Pixel Forge", Description: "Updated", LinkedInUrl: linkedInUrl));

    var company = await FindAsync("pixel-forge");
    Assert.Equal("Updated", company.Description);
    Assert.Equal("https://linkedin.com/company/pixel-forge", company.LinkedInUrl);
  }

  [Fact]
  public async Task UpsertAsync_SameLinkedInUrlAgain_IsUnchanged()
  {
    await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games", LinkedInUrl: "https://www.linkedin.com/company/acme"));

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games", LinkedInUrl: "https://WWW.LinkedIn.com/company/acme"));

    Assert.Equal(UpsertOutcome.Unchanged, result.Outcome);
    Assert.Equal("https://www.linkedin.com/company/acme", (await FindAsync("acme-games")).LinkedInUrl);
  }

  [Theory]
  [InlineData("https://example.com/company/acme")]
  [InlineData("linkedin.com/company/acme")]
  public async Task UpsertAsync_InvalidLinkedInUrl_ReportsLinkedInUrlErrorAndCreatesNothing(string linkedInUrl)
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games", LinkedInUrl: linkedInUrl)));

    Assert.Equal([nameof(CompanyUpsertInput.LinkedInUrl)], exception.Errors.Keys);
    Assert.Empty(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task UpsertAsync_LinkedInUrl_IsNotUsedAsCompanyDomain()
  {
    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games", LinkedInUrl: "https://www.linkedin.com/company/acme"));

    var company = await FindAsync("acme-games");
    Assert.Equal("https://www.linkedin.com/company/acme", company.LinkedInUrl);
    Assert.Empty(company.Domains);
    Assert.Null(company.Website);
    Assert.Empty(result.Warnings);
  }

  [Fact]
  public async Task UpsertAsync_LinkedInUrlOfAnotherCompany_DoesNotMatchIt()
  {
    var existing = await Service.CreateAsync(Input() with { LinkedInUrl = "https://linkedin.com/company/shared" });

    var result = await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games", LinkedInUrl: "https://linkedin.com/company/shared"));

    Assert.Equal(UpsertOutcome.Created, result.Outcome);
    Assert.NotEqual(existing.Id, result.CompanyId);
    Assert.Equal("https://linkedin.com/company/shared", (await FindAsync("pixel-forge")).LinkedInUrl);
  }

  private CompanyUpsertService UpserterFor(Guid userId)
  {
    return new CompanyUpsertService(
      ServiceFor(userId), new TestDbContextFactory(Database, userId), TestLocalizer.For<CompanyMessages>());
  }

  private async Task<CompanyDetails> FindAsync(string slug)
  {
    return (await Service.FindBySlugAsync(slug))!;
  }

  private async Task SaveInUiAsync(string slug)
  {
    var company = await FindAsync(slug);
    await Service.UpdateAsync(company.Id, new CompanyInput(
      company.Slug,
      company.Name,
      company.Website,
      company.Description,
      company.Domains,
      company.Aliases,
      company.LocationIds,
      company.CareersUrl,
      company.AtsProvider,
      company.AtsBoardSlug,
      company.AtsRegion));
    await Service.MarkReviewedAsync(company.Id);
  }

  private async Task AddJobBoardAsync(string name, string url)
  {
    await using var db = Database.CreateContext(SeedData.OwnerId);
    db.JobBoards.Add(new JobBoard(name, url));
    await db.SaveChangesAsync();
  }
}
