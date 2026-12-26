using Karajob.Application.Common;
using Karajob.Application.Vacancies;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.Vacancies;

public class IngestServiceTests : VacancyServiceFixture
{
  private const string PixelWebsite = "https://pixelforge.example";

  private readonly StubPageTitleReader reader = new();
  private IngestService? ingest;

  private IngestService Ingest => ingest ??= TestDbContextFactory.CreateIngestService(Database, SeedData.OwnerId, Clock, reader);

  [Fact]
  public async Task IngestVacancyAsync_UrlOnly_CreatesInboxCardWithAiLinkSource()
  {
    reader.Title = "Senior Unity Dev";

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl));

    Assert.False(result.AlreadyExisted);
    var vacancy = await LoadAsync(result.VacancyId);
    Assert.Equal(VacancyStage.Inbox, vacancy.Stage);
    Assert.Equal(VacancySource.AiLink, vacancy.Source);
    Assert.Equal(DefaultUrl, vacancy.Url);
  }

  [Fact]
  public async Task IngestVacancyAsync_BlankUrl_ThrowsValidationFailed()
  {
    await Assert.ThrowsAsync<ValidationFailedException>(() => Ingest.IngestVacancyAsync(new VacancyIngestInput("  ")));

    Assert.Equal(0, await CountVacanciesAsync());
  }

  [Fact]
  public async Task IngestVacancyAsync_InvalidUrl_ThrowsValidationFailed()
  {
    await Assert.ThrowsAsync<ValidationFailedException>(() => Ingest.IngestVacancyAsync(new VacancyIngestInput("not a url")));

    Assert.Equal(0, await CountVacanciesAsync());
  }

  [Fact]
  public async Task IngestVacancyAsync_UrlNeedsNormalizing_StoresNormalizedUrl()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput("HTTPS://Example.com/jobs/1/", Title: "T"));

    var vacancy = await LoadAsync(result.VacancyId);
    Assert.Equal(Karajob.Domain.Normalization.Normalize.VacancyUrl("HTTPS://Example.com/jobs/1/"), vacancy.Url);
  }

  [Fact]
  public async Task IngestVacancyAsync_SameUrlTwice_ReturnsExistingCardAndCreatesNothingNew()
  {
    var first = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T"));

    var second = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T"));

    Assert.True(second.AlreadyExisted);
    Assert.Equal(first.VacancyId, second.VacancyId);
    Assert.Equal(1, await CountVacanciesAsync());
  }

  [Fact]
  public async Task IngestVacancyAsync_ExistingVacancyWithEquivalentUrl_ReturnsExistingCard()
  {
    var existing = await Service.CreateAsync(Input(DefaultUrl));

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl + "/", Title: "T"));

    Assert.True(result.AlreadyExisted);
    Assert.Equal(existing.Id, result.VacancyId);
  }

  [Fact]
  public async Task IngestVacancyAsync_ExistingVacancy_ReturnsSingleWarningAboutExisting()
  {
    await Service.CreateAsync(Input(DefaultUrl));

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl));

    var warning = Assert.Single(result.Warnings);
    Assert.Contains("exist", warning, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task IngestVacancyAsync_ExistingVacancyWithCompany_ReturnsItsCompanyId()
  {
    var companyId = await CreateCompanyAsync();
    var existing = await Service.CreateAsync(Input(DefaultUrl, companyId: companyId));

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl));

    Assert.Equal(existing.Id, result.VacancyId);
    Assert.Equal(companyId, result.CompanyId);
  }

  [Fact]
  public async Task IngestVacancyAsync_ExistingVacancy_DoesNotCreateCompanyFromInput()
  {
    await Service.CreateAsync(Input(DefaultUrl));

    await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, CompanyName: "Brand New Studio"));

    Assert.Null(await Companies.FindBySlugAsync("brand-new-studio"));
  }

  [Fact]
  public async Task IngestVacancyAsync_ExistingVacancy_DoesNotChangeStoredCard()
  {
    var existing = await Service.CreateAsync(Input(DefaultUrl, title: "Original", roleId: SeedData.UnityDeveloperRoleId));

    await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "Changed", Role: "Unreal Developer"));

    var vacancy = await LoadAsync(existing.Id);
    Assert.Equal("Original", vacancy.Title);
    Assert.Equal(SeedData.UnityDeveloperRoleId, vacancy.RoleId);
  }

  [Fact]
  public async Task IngestVacancyAsync_ExistingVacancyOfAnotherUser_CreatesNewCardForCurrentUser()
  {
    var other = await TestDbContextFactory.CreateUserService(Database, SeedData.OwnerId, Clock)
      .CreateAsync(new Karajob.Application.Users.UserInput("Second", "#26a69a"));
    await ServiceFor(other.Id).CreateAsync(Input(DefaultUrl));

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T"));

    Assert.False(result.AlreadyExisted);
    Assert.Equal(1, await CountVacanciesAsync());
  }

  [Fact]
  public async Task IngestVacancyAsync_NewCompanyName_CreatesCompanyNeedingReview()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", CompanyName: "Brand New Studio"));

    var company = await Companies.FindBySlugAsync("brand-new-studio");
    Assert.NotNull(company);
    Assert.True(company.NeedsReview);
    Assert.Equal(company.Id, result.CompanyId);
    Assert.Equal(company.Id, (await LoadAsync(result.VacancyId)).CompanyId);
  }

  [Fact]
  public async Task IngestVacancyAsync_NewCompanyName_WarnsWithCompanyName()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", CompanyName: "Brand New Studio"));

    Assert.Contains(result.Warnings, w => w.Contains("Brand New Studio"));
  }

  [Fact]
  public async Task IngestVacancyAsync_CompanyMatchedByWebsiteDomain_UsesExistingCompanyWithoutCreatedWarning()
  {
    var company = await Companies.CreateAsync(new Karajob.Application.Companies.CompanyInput(
      "pixel-forge", "Pixel Forge", PixelWebsite, null, ["pixelforge.example"], [], []));

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl, Title: "T", CompanyName: "Pixel Forge Studios Ltd", CompanyWebsite: PixelWebsite));

    Assert.Equal(company.Id, result.CompanyId);
    Assert.DoesNotContain(result.Warnings, w => w.Contains("Pixel Forge Studios Ltd"));
    Assert.Null(await Companies.FindBySlugAsync("pixel-forge-studios-ltd"));
  }

  [Fact]
  public async Task IngestVacancyAsync_CompanyWebsiteIsJobBoardHost_PassesUpsertWarningThrough()
  {
    await JobBoards.CreateAsync(new Karajob.Application.JobBoards.JobBoardInput("Some Board", "https://board.example/jobs", null));

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl, Title: "T", CompanyName: "Brand New Studio", CompanyWebsite: "https://board.example"));

    Assert.Contains(result.Warnings, w => w.Contains("board.example"));
  }

  [Fact]
  public async Task IngestVacancyAsync_NoCompanyName_LeavesCompanyEmptyAndSkipsUpsert()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T"));

    Assert.Null(result.CompanyId);
    Assert.Null((await LoadAsync(result.VacancyId)).CompanyId);
  }

  [Theory]
  [InlineData("Unity Developer")]
  [InlineData("  unity   developer ")]
  public async Task IngestVacancyAsync_KnownRole_MatchesByNormalizedName(string role)
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", Role: role));

    Assert.Equal(SeedData.UnityDeveloperRoleId, (await LoadAsync(result.VacancyId)).RoleId);
    Assert.Empty(result.Warnings);
  }

  [Fact]
  public async Task IngestVacancyAsync_UnknownRole_LeavesRoleEmptyAndWarnsWithValue()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", Role: "Wizard Supreme"));

    Assert.Null((await LoadAsync(result.VacancyId)).RoleId);
    Assert.Contains(result.Warnings, w => w.Contains("Wizard Supreme"));
  }

  [Fact]
  public async Task IngestVacancyAsync_KnownLocation_MatchesByNormalizedName()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", Location: "serbia"));

    Assert.Equal(SeedData.SerbiaLocationId, (await LoadAsync(result.VacancyId)).LocationId);
    Assert.Empty(result.Warnings);
  }

  [Fact]
  public async Task IngestVacancyAsync_UnknownLocation_LeavesLocationEmptyAndWarnsWithValue()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", Location: "Atlantis"));

    Assert.Null((await LoadAsync(result.VacancyId)).LocationId);
    Assert.Contains(result.Warnings, w => w.Contains("Atlantis"));
  }

  [Theory]
  [InlineData("en")]
  [InlineData("English")]
  [InlineData("EN")]
  public async Task IngestVacancyAsync_KnownLanguage_MatchesByCodeOrName(string language)
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", Language: language));

    Assert.Equal(SeedData.EnglishLanguageId, (await LoadAsync(result.VacancyId)).LanguageId);
    Assert.Empty(result.Warnings);
  }

  [Fact]
  public async Task IngestVacancyAsync_UnknownLanguage_LeavesLanguageEmptyAndWarnsWithValue()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", Language: "Klingon"));

    Assert.Null((await LoadAsync(result.VacancyId)).LanguageId);
    Assert.Contains(result.Warnings, w => w.Contains("Klingon"));
  }

  [Fact]
  public async Task IngestVacancyAsync_ValidSalary_StoresSalaryWithCurrency()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl, Title: "T", SalaryMin: 3000, SalaryMax: 5000, SalaryCurrency: "USD"));

    var vacancy = await LoadAsync(result.VacancyId);
    Assert.Equal(3000, vacancy.Salary?.Min);
    Assert.Equal(5000, vacancy.Salary?.Max);
    Assert.Equal("USD", vacancy.Salary?.Currency);
    Assert.Empty(result.Warnings);
  }

  [Fact]
  public async Task IngestVacancyAsync_SalaryRangeInverted_DropsSalaryAndWarns()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl, Title: "T", SalaryMin: 5000, SalaryMax: 3000, SalaryCurrency: "USD"));

    var vacancy = await LoadAsync(result.VacancyId);
    Assert.Null(vacancy.Salary?.Min);
    Assert.Null(vacancy.Salary?.Max);
    Assert.Null(vacancy.Salary?.Currency);
    Assert.NotEmpty(result.Warnings);
  }

  [Fact]
  public async Task IngestVacancyAsync_UnknownCurrency_DropsSalaryAndWarnsWithCode()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl, Title: "T", SalaryMin: 3000, SalaryMax: 5000, SalaryCurrency: "XYZ"));

    var vacancy = await LoadAsync(result.VacancyId);
    Assert.Null(vacancy.Salary?.Min);
    Assert.Null(vacancy.Salary?.Max);
    Assert.Null(vacancy.Salary?.Currency);
    Assert.Contains(result.Warnings, w => w.Contains("XYZ"));
  }

  [Fact]
  public async Task IngestVacancyAsync_NoTitle_UsesPageTitle()
  {
    reader.Title = "Senior Unity Dev - Pixel Forge";

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl));

    Assert.Equal("Senior Unity Dev - Pixel Forge", (await LoadAsync(result.VacancyId)).Title);
    Assert.Equal([DefaultUrl], reader.RequestedUrls);
  }

  [Fact]
  public async Task IngestVacancyAsync_TitleGiven_DoesNotReadPage()
  {
    reader.Title = "Page Title";

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "Given Title"));

    Assert.Equal("Given Title", (await LoadAsync(result.VacancyId)).Title);
    Assert.Empty(reader.RequestedUrls);
  }

  [Fact]
  public async Task IngestVacancyAsync_NoTitleAndUnreadablePage_StillCreatesCardWithoutTitle()
  {
    reader.Title = null;

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl));

    Assert.Null((await LoadAsync(result.VacancyId)).Title);
  }

  [Fact]
  public async Task IngestVacancyAsync_FullCleanInput_MapsEveryFieldWithoutWarnings()
  {
    await Companies.CreateAsync(new Karajob.Application.Companies.CompanyInput(
      "pixel-forge", "Pixel Forge", PixelWebsite, null, ["pixelforge.example"], [], []));

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl,
      Title: "Senior Unity Developer",
      CompanyName: "Pixel Forge",
      CompanyWebsite: PixelWebsite,
      Role: "Unity Developer",
      Location: "Serbia",
      WorkFormat: WorkFormat.Hybrid,
      Language: "en",
      SalaryMin: 3000,
      SalaryMax: 5000,
      SalaryCurrency: "EUR",
      Description: "Build games"));

    var company = await Companies.FindBySlugAsync("pixel-forge");
    var vacancy = await LoadAsync(result.VacancyId);
    Assert.False(result.AlreadyExisted);
    Assert.Empty(result.Warnings);
    Assert.NotNull(company);
    Assert.Equal(company.Id, result.CompanyId);
    Assert.Equal(VacancyStage.Inbox, vacancy.Stage);
    Assert.Equal(VacancySource.AiLink, vacancy.Source);
    Assert.Equal("Senior Unity Developer", vacancy.Title);
    Assert.Equal(company.Id, vacancy.CompanyId);
    Assert.Equal(SeedData.UnityDeveloperRoleId, vacancy.RoleId);
    Assert.Equal(SeedData.SerbiaLocationId, vacancy.LocationId);
    Assert.Equal(SeedData.EnglishLanguageId, vacancy.LanguageId);
    Assert.Equal(WorkFormat.Hybrid, vacancy.WorkFormat);
    Assert.Equal(3000, vacancy.Salary?.Min);
    Assert.Equal(5000, vacancy.Salary?.Max);
    Assert.Equal("EUR", vacancy.Salary?.Currency);
    Assert.Equal("Build games", vacancy.Description);
  }

  [Fact]
  public async Task IngestVacancyAsync_SimilarVacancyAtSameCompanyAndRole_CreatesCardAndWarnsWithSimilarUrl()
  {
    var company = await Companies.CreateAsync(new Karajob.Application.Companies.CompanyInput(
      "pixel-forge", "Pixel Forge", PixelWebsite, null, ["pixelforge.example"], [], []));
    const string similarUrl = "https://example.com/jobs/other";
    await Service.CreateAsync(Input(similarUrl, companyId: company.Id, roleId: SeedData.UnityDeveloperRoleId));

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl,
      Title: "T",
      CompanyName: "Pixel Forge",
      CompanyWebsite: PixelWebsite,
      Role: "Unity Developer"));

    Assert.False(result.AlreadyExisted);
    Assert.Equal(2, await CountVacanciesAsync());
    Assert.Contains(result.Warnings, w => w.Contains(similarUrl));
  }

  [Fact]
  public async Task IngestVacancyAsync_SimilarVacancyWithRelatedRole_WarnsWithSimilarUrl()
  {
    var catalogs = TestDbContextFactory.CreateCatalogService(Database, SeedData.OwnerId);
    await catalogs.UpdateRoleAsync(SeedData.UnityDeveloperRoleId, "Unity Developer", "Gameplay");
    await catalogs.UpdateRoleAsync(SeedData.UnrealDeveloperRoleId, "Unreal Developer", "Gameplay");
    var company = await Companies.CreateAsync(new Karajob.Application.Companies.CompanyInput(
      "pixel-forge", "Pixel Forge", PixelWebsite, null, ["pixelforge.example"], [], []));
    const string relatedUrl = "https://example.com/jobs/other";
    await Service.CreateAsync(Input(relatedUrl, companyId: company.Id, roleId: SeedData.UnrealDeveloperRoleId));

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl,
      Title: "T",
      CompanyName: "Pixel Forge",
      CompanyWebsite: PixelWebsite,
      Role: "Unity Developer"));

    Assert.Contains(result.Warnings, w => w.Contains(relatedUrl));
  }

  [Fact]
  public async Task IngestVacancyAsync_ExistingVacancyWithOtherRole_DoesNotWarnAboutSimilar()
  {
    var company = await Companies.CreateAsync(new Karajob.Application.Companies.CompanyInput(
      "pixel-forge", "Pixel Forge", PixelWebsite, null, ["pixelforge.example"], [], []));
    const string otherUrl = "https://example.com/jobs/other";
    await Service.CreateAsync(Input(otherUrl, companyId: company.Id, roleId: SeedData.UnrealDeveloperRoleId));

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl,
      Title: "T",
      CompanyName: "Pixel Forge",
      CompanyWebsite: PixelWebsite,
      Role: "Unity Developer"));

    Assert.DoesNotContain(result.Warnings, w => w.Contains(otherUrl));
  }

  [Fact]
  public async Task ListAsync_IngestedCard_ReturnsAiLinkSource()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T"));

    var item = Assert.Single(await Service.ListAsync(VacancyStage.Inbox));

    Assert.Equal(result.VacancyId, item.Id);
    Assert.Equal(VacancySource.AiLink, item.Source);
  }

  [Fact]
  public async Task ListAsync_ManuallyCreatedCard_DoesNotReturnAiLinkSource()
  {
    await Service.CreateAsync(Input(DefaultUrl));

    var item = Assert.Single(await Service.ListAsync(VacancyStage.Inbox));

    Assert.NotEqual(VacancySource.AiLink, item.Source);
  }

  [Fact]
  public async Task IngestVacancyAsync_CompanyMatchedByWebsiteDomain_DoesNotChangeCompany()
  {
    await Companies.CreateAsync(new Karajob.Application.Companies.CompanyInput(
      "pixel-forge", "Pixel Forge", PixelWebsite, null, ["pixelforge.example"], [], []));

    await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl, Title: "T", CompanyName: "Pixel Forge Studios Ltd", CompanyWebsite: "https://pixelforge.example/careers"));

    var company = await Companies.FindBySlugAsync("pixel-forge");
    Assert.NotNull(company);
    Assert.Equal("Pixel Forge", company.Name);
    Assert.Equal(PixelWebsite, company.Website);
    Assert.False(company.NeedsReview);
  }

  [Fact]
  public async Task IngestVacancyAsync_NamesakeCompanyOnOtherDomain_CreatesCardWithoutCompanyAndWarns()
  {
    await Companies.CreateAsync(new Karajob.Application.Companies.CompanyInput(
      "pixel-forge", "Pixel Forge", PixelWebsite, null, ["pixelforge.example"], [], []));

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl, Title: "T", CompanyName: "Pixel Forge", CompanyWebsite: "https://other-pixel.example"));

    Assert.False(result.AlreadyExisted);
    Assert.Null(result.CompanyId);
    Assert.Null((await LoadAsync(result.VacancyId)).CompanyId);
    Assert.Contains(result.Warnings, w => w.Contains("Pixel Forge"));
  }

  [Fact]
  public async Task IngestVacancyAsync_InvalidCompanyWebsite_CreatesCardWithoutCompanyAndWarns()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl, Title: "T", CompanyName: "Brand New Studio", CompanyWebsite: "not a url"));

    Assert.Null(result.CompanyId);
    Assert.Null(await Companies.FindBySlugAsync("brand-new-studio"));
    Assert.Contains(result.Warnings, w => w.Contains("Brand New Studio"));
  }

  [Fact]
  public async Task IngestVacancyAsync_WebsiteWithoutCompanyName_WarnsAndLeavesCompanyEmpty()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", CompanyWebsite: PixelWebsite));

    Assert.Null(result.CompanyId);
    Assert.Contains(result.Warnings, w => w.Contains(PixelWebsite));
  }

  [Fact]
  public async Task IngestVacancyAsync_WorkFormatNone_StoresNoWorkFormat()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", WorkFormat: WorkFormat.None));

    Assert.Null((await LoadAsync(result.VacancyId)).WorkFormat);
    Assert.Empty(result.Warnings);
  }

  [Fact]
  public async Task IngestVacancyAsync_UndefinedWorkFormat_StoresNoWorkFormatAndWarns()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", WorkFormat: (WorkFormat)99));

    Assert.Null((await LoadAsync(result.VacancyId)).WorkFormat);
    Assert.Contains(result.Warnings, w => w.Contains("99"));
  }

  [Fact]
  public async Task IngestVacancyAsync_CombinedWorkFormat_StoresIt()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(
      DefaultUrl, Title: "T", WorkFormat: WorkFormat.Remote | WorkFormat.Relocation));

    Assert.Equal(WorkFormat.Remote | WorkFormat.Relocation, (await LoadAsync(result.VacancyId)).WorkFormat);
  }

  [Fact]
  public async Task IngestVacancyAsync_SalaryWithoutCurrency_DropsSalaryAndWarns()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", SalaryMin: 3000));

    Assert.Null((await LoadAsync(result.VacancyId)).Salary);
    Assert.NotEmpty(result.Warnings);
  }

  [Fact]
  public async Task IngestVacancyAsync_LowercaseCurrency_StoresUppercaseCode()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", SalaryMin: 3000, SalaryCurrency: "eur"));

    Assert.Equal("EUR", (await LoadAsync(result.VacancyId)).Salary?.Currency);
  }

  [Fact]
  public async Task IngestVacancyAsync_BlankTitle_UsesPageTitle()
  {
    reader.Title = "From Page";

    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "   "));

    Assert.Equal("From Page", (await LoadAsync(result.VacancyId)).Title);
  }

  [Fact]
  public async Task IngestVacancyAsync_BlankCompanyName_SkipsCompany()
  {
    var result = await Ingest.IngestVacancyAsync(new VacancyIngestInput(DefaultUrl, Title: "T", CompanyName: "   "));

    Assert.Null(result.CompanyId);
    Assert.Empty(result.Warnings);
  }
}
