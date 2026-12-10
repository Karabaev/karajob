using Karajob.Application.Common;
using Karajob.Application.Companies;
using Karajob.Application.Resources;
using Karajob.Domain.Companies;
using Karajob.Domain.JobBoards;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.Companies;

public class CompanyLookupTests : CompanyServiceFixture
{
  private CompanyUpsertService Upserter => UpserterFor(SeedData.OwnerId);

  [Fact]
  public async Task LookupAsync_NoSuchCompany_ReturnsNotExisting()
  {
    await Service.CreateAsync(Input());

    var result = await Upserter.LookupAsync(new CompanyLookupInput("Acme Games", "acme", "https://acme.com"));

    Assert.False(result.Exists);
    Assert.Null(result.Company);
  }

  [Fact]
  public async Task LookupAsync_FoundCompany_ReturnsFullProfile()
  {
    var created = await Service.CreateAsync(Input(
      website: "https://pixelforge.example",
      description: "Makes games",
      domains: ["pixelforge.example", "pf.example"],
      aliases: ["PF Studio"]) with
    {
      LocationIds = [SeedData.SerbiaLocationId, SeedData.EuLocationId],
      CareersUrl = "https://jobs.lever.co/pixel-forge",
    });
    var project = await Service.AddProjectAsync(
      created.Id, NewProject(genre: "RPG", engineId: SeedData.UnityEngineId, url: "https://dragon.example"));
    await Service.SaveNoteAsync(created.Id, "good place", true);

    var result = await Upserter.LookupAsync(new CompanyLookupInput("Pixel Forge"));

    Assert.True(result.Exists);
    var company = Assert.IsType<CompanyProfile>(result.Company);
    Assert.Equal("pixel-forge", company.Slug);
    Assert.Equal("Pixel Forge", company.Name);
    Assert.Equal("https://pixelforge.example", company.Website);
    Assert.Equal("https://jobs.lever.co/pixel-forge", company.CareersUrl);
    Assert.Equal("Makes games", company.Description);
    Assert.Equal(["pf.example", "pixelforge.example"], company.Domains);
    Assert.Equal(["pf studio"], company.Aliases);
    Assert.Equal(["EU", "Serbia"], company.Locations);
    Assert.False(company.NeedsReview);
    Assert.Equal("good place", company.Note);
    Assert.True(company.IsBlacklisted);
    var found = Assert.Single(company.Projects);
    Assert.Equal(project.Id, found.Id);
    Assert.Equal("Dragon Quest", found.Name);
    Assert.Equal("RPG", found.Genre);
    Assert.Equal("Unity", found.EngineName);
    Assert.Equal(ProjectStatus.InDevelopment, found.Status);
    Assert.Equal("https://dragon.example", found.Url);
  }

  [Fact]
  public async Task LookupAsync_CompanyAwaitingReview_ReportsNeedsReview()
  {
    await Upserter.UpsertAsync(new CompanyUpsertInput("Acme Games"));

    var result = await Upserter.LookupAsync(new CompanyLookupInput("Acme Games"));

    Assert.True(result.Company?.NeedsReview);
  }

  [Fact]
  public async Task LookupAsync_OtherUsersNoteAndBlacklist_AreNotVisible()
  {
    var created = await Service.CreateAsync(Input());
    var second = await PersistenceFixtures.AddUserAsync(Database);
    await ServiceFor(second.Id).SaveNoteAsync(created.Id, "theirs", true);

    var result = await Upserter.LookupAsync(new CompanyLookupInput("Pixel Forge"));

    Assert.True(result.Exists);
    Assert.Null(result.Company!.Note);
    Assert.False(result.Company.IsBlacklisted);
  }

  [Fact]
  public async Task LookupAsync_CurrentUserWithOwnNote_ReturnsOwnNote()
  {
    var created = await Service.CreateAsync(Input());
    var second = await PersistenceFixtures.AddUserAsync(Database);
    await Service.SaveNoteAsync(created.Id, "owners", false);
    await ServiceFor(second.Id).SaveNoteAsync(created.Id, "theirs", true);

    var result = await UpserterFor(second.Id).LookupAsync(new CompanyLookupInput("Pixel Forge"));

    Assert.Equal("theirs", result.Company?.Note);
    Assert.True(result.Company?.IsBlacklisted);
  }

  [Fact]
  public async Task LookupAsync_ExplicitSlug_WinsOverDomainMatch()
  {
    await Service.CreateAsync(Input(slug: "by-domain", name: "By Domain", domains: ["shared.example"]));
    await Service.CreateAsync(Input(slug: "by-slug", name: "By Slug"));

    var result = await Upserter.LookupAsync(new CompanyLookupInput("By Domain", "by-slug", "https://shared.example"));

    Assert.Equal("by-slug", result.Company?.Slug);
  }

  [Fact]
  public async Task LookupAsync_SlugWithDifferentCaseAndPadding_IsNormalized()
  {
    await Service.CreateAsync(Input());

    var result = await Upserter.LookupAsync(new CompanyLookupInput("Unrelated", "  Pixel-Forge  "));

    Assert.Equal("pixel-forge", result.Company?.Slug);
  }

  [Fact]
  public async Task LookupAsync_WebsiteDomain_FindsCompanyWithAnotherName()
  {
    await Service.CreateAsync(Input(domains: ["pixelforge.example"]));

    var result = await Upserter.LookupAsync(
      new CompanyLookupInput("Other Name", Website: "https://www.pixelforge.example/about"));

    Assert.Equal("pixel-forge", result.Company?.Slug);
  }

  [Theory]
  [InlineData("PIXEL FORGE")]
  [InlineData("  Pixel Forge  ")]
  [InlineData("PF Studio")]
  public async Task LookupAsync_NameOrAlias_FindsCompany(string name)
  {
    await Service.CreateAsync(Input(slug: "pf", aliases: ["PF Studio"]));

    var result = await Upserter.LookupAsync(new CompanyLookupInput(name));

    Assert.Equal("pf", result.Company?.Slug);
  }

  [Fact]
  public async Task LookupAsync_SlugOfName_FindsCompanyWithAnotherName()
  {
    await Service.CreateAsync(Input(slug: "acme-games", name: "Acme Interactive"));

    var result = await Upserter.LookupAsync(new CompanyLookupInput("Acme Games"));

    Assert.Equal("acme-games", result.Company?.Slug);
  }

  [Fact]
  public async Task LookupAsync_UnknownSlugMatchingNamesakeWithoutDomains_ReturnsNamesake()
  {
    await Service.CreateAsync(Input());

    var result = await Upserter.LookupAsync(new CompanyLookupInput("Pixel Forge", "pixel-forge-games"));

    Assert.Equal("pixel-forge", result.Company?.Slug);
  }

  [Fact]
  public async Task LookupAsync_NamesakeWithDomainAndNoWebsite_ReturnsNamesake()
  {
    await Service.CreateAsync(Input(domains: ["pixelforge.example"]));

    var result = await Upserter.LookupAsync(new CompanyLookupInput("Pixel Forge"));

    Assert.Equal("pixel-forge", result.Company?.Slug);
  }

  [Fact]
  public async Task LookupAsync_NamesakeWithoutDomainsAndWebsiteGiven_ReturnsNamesake()
  {
    await Service.CreateAsync(Input());

    var result = await Upserter.LookupAsync(new CompanyLookupInput("Pixel Forge", Website: "https://other.example"));

    Assert.Equal("pixel-forge", result.Company?.Slug);
  }

  [Theory]
  [InlineData("Pixel Forge")]
  [InlineData("PF Studio")]
  public async Task LookupAsync_NamesakeWithDifferentDomain_ThrowsNamingExistingCompany(string name)
  {
    await Service.CreateAsync(Input(slug: "pf-slug", domains: ["pixelforge.example"], aliases: ["PF Studio"]));

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Upserter.LookupAsync(new CompanyLookupInput(name, Website: "https://other.example")));

    Assert.Contains("Pixel Forge", exception.Message);
    Assert.Contains("pf-slug", exception.Message);
  }

  [Fact]
  public async Task LookupAsync_NamesakeWithDifferentDomainAndNewSlug_ReturnsNotExisting()
  {
    await Service.CreateAsync(Input(domains: ["pixelforge.example"]));

    var result = await Upserter.LookupAsync(
      new CompanyLookupInput("Pixel Forge", "pixel-forge-games", "https://other.example"));

    Assert.False(result.Exists);
    Assert.Null(result.Company);
  }

  [Theory]
  [InlineData("linkedin.com")]
  [InlineData("rs.linkedin.com")]
  [InlineData("greenhouse.io")]
  public async Task LookupAsync_WebsiteOnJobBoardOrAtsHost_IsIgnoredForNamesakeMatching(string host)
  {
    await Service.CreateAsync(Input(domains: ["pixelforge.example"]));

    var result = await Upserter.LookupAsync(
      new CompanyLookupInput("Pixel Forge", Website: $"https://{host}/company/pixel-forge"));

    Assert.Equal("pixel-forge", result.Company?.Slug);
  }

  [Fact]
  public async Task LookupAsync_WebsiteOnJobBoardHostStoredAsDomain_DoesNotMatchByIt()
  {
    await Service.CreateAsync(Input(domains: ["linkedin.com"]));

    var result = await Upserter.LookupAsync(
      new CompanyLookupInput("Acme Games", Website: "https://linkedin.com/company/acme"));

    Assert.False(result.Exists);
  }

  [Fact]
  public async Task LookupAsync_WebsiteOnCatalogJobBoardHost_IsIgnoredForNamesakeMatching()
  {
    await AddJobBoardAsync("Djinni", "https://djinni.co/jobs");
    await Service.CreateAsync(Input(domains: ["pixelforge.example"]));

    var result = await Upserter.LookupAsync(
      new CompanyLookupInput("Pixel Forge", Website: "https://djinni.co/jobs/company-pixel-forge"));

    Assert.Equal("pixel-forge", result.Company?.Slug);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public async Task LookupAsync_BlankName_Throws(string name)
  {
    await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Upserter.LookupAsync(new CompanyLookupInput(name, "pixel-forge")));
  }

  [Fact]
  public async Task LookupAsync_InvalidWebsite_ThrowsEvenWhenNameMatches()
  {
    await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Upserter.LookupAsync(new CompanyLookupInput("Pixel Forge", Website: "not a url")));
  }

  [Fact]
  public async Task LookupAsync_InvalidSlug_ThrowsEvenWhenNameMatches()
  {
    await Service.CreateAsync(Input());

    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Upserter.LookupAsync(new CompanyLookupInput("Pixel Forge", "Foo Bar")));
  }

  [Fact]
  public async Task LookupAsync_NoSuchCompany_CreatesNothing()
  {
    await Upserter.LookupAsync(new CompanyLookupInput("Acme Games", "acme", "https://acme.com"));

    Assert.Empty(await Service.SearchAsync(null));
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task LookupAsync_FoundCompanyWithNewValues_ChangesNothing(bool needsReview)
  {
    await Service.CreateAsync(Input(website: "https://pixelforge.example", domains: ["pixelforge.example"]), needsReview);

    await Upserter.LookupAsync(new CompanyLookupInput("Pixel Forge Studios", "pixel-forge", "https://new.example"));

    var company = Assert.Single(await Service.SearchAsync(null));
    Assert.Equal("Pixel Forge", company.Name);
    Assert.Equal(["pixelforge.example"], company.Domains);
    Assert.Equal(needsReview, company.NeedsReview);
    Assert.Equal("https://pixelforge.example", (await Service.FindBySlugAsync("pixel-forge"))!.Website);
    await using var db = Database.CreateContext(SeedData.OwnerId);
    Assert.Empty(await db.UserCompanyNotes.ToListAsync());
  }

  [Fact]
  public async Task LookupAsync_StoredDomainAmongGivenDomains_FindsCompany()
  {
    await Service.CreateAsync(Input(domains: ["pixelforge.example", "pf.example"]));

    var result = await Upserter.LookupAsync(
      new CompanyLookupInput("Forge Games", Website: "https://forgegames.example", Domains: ["https://www.pf.example/about"]));

    Assert.Equal("pixel-forge", result.Company?.Slug);
  }

  [Fact]
  public async Task LookupAsync_StoredAliasAmongGivenAliases_FindsCompany()
  {
    await Service.CreateAsync(Input(aliases: ["PF Studio"]));

    var result = await Upserter.LookupAsync(new CompanyLookupInput("Forge Games", Aliases: [" PF studio "]));

    Assert.Equal("pixel-forge", result.Company?.Slug);
  }

  [Fact]
  public async Task LookupAsync_JobBoardHostAmongGivenDomains_DoesNotMatchByIt()
  {
    await Service.CreateAsync(Input(domains: ["jobs.lever.co"]));

    var result = await Upserter.LookupAsync(new CompanyLookupInput("Forge Games", Domains: ["jobs.lever.co"]));

    Assert.False(result.Exists);
  }

  [Fact]
  public async Task LookupAsync_InvalidDomain_Throws()
  {
    await Assert.ThrowsAsync<ValidationFailedException>(
      () => Upserter.LookupAsync(new CompanyLookupInput("Forge Games", Domains: ["not a domain"])));
  }

  private CompanyUpsertService UpserterFor(Guid userId)
  {
    return new CompanyUpsertService(
      ServiceFor(userId), new TestDbContextFactory(Database, userId), TestLocalizer.For<CompanyMessages>());
  }

  private async Task AddJobBoardAsync(string name, string url)
  {
    await using var db = Database.CreateContext(SeedData.OwnerId);
    db.JobBoards.Add(new JobBoard(name, url));
    await db.SaveChangesAsync();
  }
}
