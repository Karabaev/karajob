using Karajob.Application.Companies;
using Karajob.Domain.Companies;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Persistence;

namespace Karajob.Tests.Application.Companies;

public class CompanyImportServiceTests : CompanyServiceFixture
{
  private CompanyImportService Importer => TestDbContextFactory.CreateCompanyImportService(Database, SeedData.OwnerId);

  private static CompanyImportRow Row(string? name, string? website = null, string? careersUrl = null)
  {
    return new CompanyImportRow(name, website, careersUrl);
  }

  private async Task<CompanyDetails> FindAsync(string slug)
  {
    return (await Service.FindBySlugAsync(slug))!;
  }

  [Fact]
  public async Task ImportAsync_NewCompany_IsCreatedWithNeedsReview()
  {
    var result = await Importer.ImportAsync([Row("Acme Games", "https://www.acme.com", "https://boards.greenhouse.io/acme")]);

    var row = Assert.Single(result.Rows);
    Assert.Equal(CompanyImportOutcome.Created, row.Outcome);
    var company = await FindAsync("acme-games");
    Assert.Equal("Acme Games", company.Name);
    Assert.True(company.NeedsReview);
  }

  [Fact]
  public async Task ImportAsync_NewCompany_StoresDomainWebsiteAndCareersUrl()
  {
    await Importer.ImportAsync([Row("Acme Games", "https://www.acme.com", "https://boards.greenhouse.io/acme")]);

    var company = await FindAsync("acme-games");
    Assert.Equal(["acme.com"], company.Domains);
    Assert.Equal("https://www.acme.com", company.Website);
    Assert.Equal("https://boards.greenhouse.io/acme", company.CareersUrl);
  }

  [Fact]
  public async Task ImportAsync_NewCompanyWithBoardUrl_DetectsAtsBoard()
  {
    await Importer.ImportAsync([Row("Acme Games", "https://acme.com", "https://boards.greenhouse.io/acme")]);

    var company = await FindAsync("acme-games");
    Assert.Equal(AtsProvider.Greenhouse, company.AtsProvider);
    Assert.Equal("acme", company.AtsBoardSlug);
  }

  [Fact]
  public async Task ImportAsync_NewCompanyWithUnknownCareersHost_IsCreatedWithoutBoard()
  {
    var result = await Importer.ImportAsync([Row("Acme Games", "https://acme.com", "https://acme.com/careers")]);

    Assert.Equal(CompanyImportOutcome.Created, Assert.Single(result.Rows).Outcome);
    var company = await FindAsync("acme-games");
    Assert.Equal("https://acme.com/careers", company.CareersUrl);
    Assert.Null(company.AtsProvider);
    Assert.Null(company.AtsBoardSlug);
  }

  [Fact]
  public async Task ImportAsync_NewCompanyWithoutWebsite_HasNoDomains()
  {
    await Importer.ImportAsync([Row("Acme Games")]);

    var company = await FindAsync("acme-games");
    Assert.Empty(company.Domains);
    Assert.Null(company.Website);
  }

  [Fact]
  public async Task ImportAsync_MatchedByDomain_FillsBoardAndKeepsNameAndFlag()
  {
    await Service.CreateAsync(Input(slug: "pixel-forge", name: "Pixel Forge", domains: ["pixelforge.example"]));

    var result = await Importer.ImportAsync([Row("Totally Different Name", "https://www.pixelforge.example/about", "https://boards.greenhouse.io/pixelforge")]);

    Assert.Equal(CompanyImportOutcome.Updated, Assert.Single(result.Rows).Outcome);
    var company = await FindAsync("pixel-forge");
    Assert.Equal("Pixel Forge", company.Name);
    Assert.False(company.NeedsReview);
    Assert.Equal("https://boards.greenhouse.io/pixelforge", company.CareersUrl);
    Assert.Equal(AtsProvider.Greenhouse, company.AtsProvider);
    Assert.Equal("pixelforge", company.AtsBoardSlug);
    Assert.Single((await Service.SearchAsync(null)));
  }

  [Fact]
  public async Task ImportAsync_MatchedByDomain_DoesNotOverwriteExistingCareersUrl()
  {
    await Service.CreateAsync(new CompanyInput("pixel-forge", "Pixel Forge", null, null, ["pixelforge.example"], [], [], "https://pixelforge.example/jobs"));

    var result = await Importer.ImportAsync([Row("Pixel Forge", "https://pixelforge.example", "https://boards.greenhouse.io/pixelforge")]);

    Assert.Equal(CompanyImportOutcome.Updated, Assert.Single(result.Rows).Outcome);
    var company = await FindAsync("pixel-forge");
    Assert.Equal("https://pixelforge.example/jobs", company.CareersUrl);
    Assert.Equal("pixelforge", company.AtsBoardSlug);
  }

  [Fact]
  public async Task ImportAsync_MatchedByDomain_DoesNotOverwriteExistingBoard()
  {
    await Service.CreateAsync(new CompanyInput("pixel-forge", "Pixel Forge", null, null, ["pixelforge.example"], [], [], "https://jobs.lever.co/pixel-forge"));

    var result = await Importer.ImportAsync([Row("Pixel Forge", "https://pixelforge.example", "https://boards.greenhouse.io/pixelforge")]);

    Assert.Equal(CompanyImportOutcome.Unchanged, Assert.Single(result.Rows).Outcome);
    var company = await FindAsync("pixel-forge");
    Assert.Equal(AtsProvider.Lever, company.AtsProvider);
    Assert.Equal("pixel-forge", company.AtsBoardSlug);
  }

  [Fact]
  public async Task ImportAsync_MatchedByDomain_KeepsNeedsReviewOfExistingCompany()
  {
    await Service.CreateAsync(Input(slug: "pixel-forge", name: "Pixel Forge", domains: ["pixelforge.example"]), needsReview: true);

    await Importer.ImportAsync([Row("Pixel Forge", "https://pixelforge.example", "https://boards.greenhouse.io/pixelforge")]);

    Assert.True((await FindAsync("pixel-forge")).NeedsReview);
  }

  [Fact]
  public async Task ImportAsync_MatchedBySlug_FillsCareers()
  {
    await Service.CreateAsync(Input(slug: "pixel-forge", name: "Pixel Forge"));

    var result = await Importer.ImportAsync([Row("Pixel Forge", null, "https://jobs.lever.co/pixel-forge")]);

    Assert.Equal(CompanyImportOutcome.Updated, Assert.Single(result.Rows).Outcome);
    var company = await FindAsync("pixel-forge");
    Assert.Equal(AtsProvider.Lever, company.AtsProvider);
    Assert.Single(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task ImportAsync_MatchedByAlias_FillsCareers()
  {
    await Service.CreateAsync(Input(slug: "pixel-forge", name: "Pixel Forge", aliases: ["PF Studio"]));

    var result = await Importer.ImportAsync([Row("PF Studio", null, "https://jobs.lever.co/pixel-forge")]);

    Assert.Equal(CompanyImportOutcome.Updated, Assert.Single(result.Rows).Outcome);
    Assert.Equal(AtsProvider.Lever, (await FindAsync("pixel-forge")).AtsProvider);
    Assert.Single(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task ImportAsync_DomainMatchWinsOverSlugMatch()
  {
    await Service.CreateAsync(Input(slug: "by-domain", name: "By Domain", domains: ["shared.example"]));
    await Service.CreateAsync(Input(slug: "by-slug", name: "By Slug"));

    await Importer.ImportAsync([Row("By Slug", "https://shared.example", "https://jobs.lever.co/shared")]);

    Assert.Equal(AtsProvider.Lever, (await FindAsync("by-domain")).AtsProvider);
    Assert.Null((await FindAsync("by-slug")).AtsProvider);
  }

  [Fact]
  public async Task ImportAsync_MatchedRowWithoutCareersUrl_IsUnchanged()
  {
    await Service.CreateAsync(Input(slug: "pixel-forge", name: "Pixel Forge", domains: ["pixelforge.example"]));

    var result = await Importer.ImportAsync([Row("Pixel Forge", "https://pixelforge.example")]);

    Assert.Equal(CompanyImportOutcome.Unchanged, Assert.Single(result.Rows).Outcome);
    Assert.Null((await FindAsync("pixel-forge")).CareersUrl);
  }

  [Fact]
  public async Task ImportAsync_MatchedRowWithSameBoardAlreadySet_IsUnchanged()
  {
    await Service.CreateAsync(new CompanyInput("pixel-forge", "Pixel Forge", null, null, [], [], [], "https://boards.greenhouse.io/pixelforge"));

    var result = await Importer.ImportAsync([Row("Pixel Forge", null, "https://boards.greenhouse.io/pixelforge")]);

    Assert.Equal(CompanyImportOutcome.Unchanged, Assert.Single(result.Rows).Outcome);
  }

  [Fact]
  public async Task ImportAsync_BoardOwnedByAnotherCompany_FailsRowAndContinues()
  {
    await Service.CreateAsync(new CompanyInput("owner", "Owner", null, null, [], [], [], "https://boards.greenhouse.io/shared"));

    var result = await Importer.ImportAsync([
      Row("Newcomer", "https://newcomer.example", "https://boards.greenhouse.io/shared"),
      Row("Second", "https://second.example", "https://boards.greenhouse.io/second")]);

    Assert.Equal(CompanyImportOutcome.Failed, result.Rows[0].Outcome);
    Assert.False(string.IsNullOrWhiteSpace(result.Rows[0].Message));
    Assert.Equal(CompanyImportOutcome.Created, result.Rows[1].Outcome);
    Assert.Null(await Service.FindBySlugAsync("newcomer"));
    Assert.NotNull(await Service.FindBySlugAsync("second"));
  }

  [Fact]
  public async Task ImportAsync_MatchedRowWithBoardOwnedByAnotherCompany_Fails()
  {
    await Service.CreateAsync(new CompanyInput("owner", "Owner", null, null, [], [], [], "https://boards.greenhouse.io/shared"));
    await Service.CreateAsync(Input(slug: "pixel-forge", name: "Pixel Forge"));

    var result = await Importer.ImportAsync([Row("Pixel Forge", null, "https://boards.greenhouse.io/shared")]);

    var row = Assert.Single(result.Rows);
    Assert.Equal(CompanyImportOutcome.Failed, row.Outcome);
    Assert.False(string.IsNullOrWhiteSpace(row.Message));
    Assert.Null((await FindAsync("pixel-forge")).AtsProvider);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task ImportAsync_BlankName_FailsRow(string? name)
  {
    var result = await Importer.ImportAsync([Row(name, "https://acme.com")]);

    var row = Assert.Single(result.Rows);
    Assert.Equal(CompanyImportOutcome.Failed, row.Outcome);
    Assert.False(string.IsNullOrWhiteSpace(row.Message));
    Assert.Empty(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task ImportAsync_InvalidCareersUrl_FailsRowAndCreatesNothing()
  {
    var result = await Importer.ImportAsync([Row("Acme Games", "https://acme.com", "not a url")]);

    var row = Assert.Single(result.Rows);
    Assert.Equal(CompanyImportOutcome.Failed, row.Outcome);
    Assert.False(string.IsNullOrWhiteSpace(row.Message));
    Assert.Empty(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task ImportAsync_InvalidWebsite_FailsRow()
  {
    var result = await Importer.ImportAsync([Row("Acme Games", "not a url")]);

    Assert.Equal(CompanyImportOutcome.Failed, Assert.Single(result.Rows).Outcome);
    Assert.Empty(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task ImportAsync_SlugTakenByUnrelatedCompany_FailsRow()
  {
    await Service.CreateAsync(Input(slug: "acme-games", name: "Totally Other Studio", domains: ["other.example"]));

    var result = await Importer.ImportAsync([Row("Acme Games", "https://acme.com")]);

    var row = Assert.Single(result.Rows);
    Assert.Equal(CompanyImportOutcome.Failed, row.Outcome);
  }

  [Fact]
  public async Task ImportAsync_DuplicateRowsInOneFile_SecondMatchesFirst()
  {
    var result = await Importer.ImportAsync([
      Row("Acme Games", "https://acme.com"),
      Row("Acme Games", "https://acme.com", "https://boards.greenhouse.io/acme")]);

    Assert.Equal(CompanyImportOutcome.Created, result.Rows[0].Outcome);
    Assert.Equal(CompanyImportOutcome.Updated, result.Rows[1].Outcome);
    Assert.Single(await Service.SearchAsync(null));
    Assert.Equal("acme", (await FindAsync("acme-games")).AtsBoardSlug);
  }

  [Fact]
  public async Task ImportAsync_DuplicateRowsWithoutCareers_SecondIsUnchanged()
  {
    var result = await Importer.ImportAsync([Row("Acme Games"), Row("Acme Games")]);

    Assert.Equal(CompanyImportOutcome.Created, result.Rows[0].Outcome);
    Assert.Equal(CompanyImportOutcome.Unchanged, result.Rows[1].Outcome);
    Assert.Single(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task ImportAsync_Rows_AreNumberedFromOneInInputOrderWithNames()
  {
    var result = await Importer.ImportAsync([Row("First"), Row(null), Row("Third")]);

    Assert.Equal([1, 2, 3], result.Rows.Select(r => r.RowNumber));
    Assert.Equal("First", result.Rows[0].Name);
    Assert.Equal("Third", result.Rows[2].Name);
  }

  [Fact]
  public async Task ImportAsync_MixedRows_CountsEachOutcome()
  {
    await Service.CreateAsync(Input(slug: "existing", name: "Existing"));
    await Service.CreateAsync(Input(slug: "untouched", name: "Untouched"));

    var result = await Importer.ImportAsync([
      Row("Brand New"),
      Row("Existing", null, "https://jobs.lever.co/existing"),
      Row("Untouched"),
      Row(null)]);

    Assert.Equal(1, result.Created);
    Assert.Equal(1, result.Updated);
    Assert.Equal(1, result.Unchanged);
    Assert.Equal(1, result.Failed);
  }

  [Fact]
  public async Task ImportAsync_EmptyInput_ReturnsEmptyResult()
  {
    var result = await Importer.ImportAsync([]);

    Assert.Empty(result.Rows);
    Assert.Equal(0, result.Created + result.Updated + result.Unchanged + result.Failed);
  }

  [Theory]
  [InlineData("https://localhost")]
  [InlineData("https://intranet")]
  [InlineData("https://10.0.0.1")]
  public async Task ImportAsync_WebsiteWithoutPublicDomain_FailsRowAndContinues(string website)
  {
    var result = await Importer.ImportAsync([Row("Local Studio", website), Row("Acme Games", "https://acme.com")]);

    Assert.Equal(CompanyImportOutcome.Failed, result.Rows[0].Outcome);
    Assert.Equal(CompanyImportOutcome.Created, result.Rows[1].Outcome);
  }
}
