using Karajob.Application.Common;
using Karajob.Application.Companies;
using Karajob.Application.JobBoards;
using Karajob.Application.Users;
using Karajob.Application.Vacancies;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.Vacancies;

public class VacancyUpdateTests : VacancyServiceFixture
{
  private const string PixelWebsite = "https://pixelforge.example";
  private const string OtherUrl = "https://example.com/jobs/2";

  private readonly StubPageTitleReader reader = new();
  private IngestService? ingest;

  private IngestService Ingest => ingest ??= TestDbContextFactory.CreateIngestService(Database, SeedData.OwnerId, Clock, reader);

  [Fact]
  public async Task UpdateVacancyAsync_OnlyTitle_ChangesTitleAndKeepsEveryOtherField()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Title: "New title"));

    Assert.Equal(before.Id, result.VacancyId);
    Assert.Empty(result.Warnings);
    var after = await DetailsAsync(before.Id);
    Assert.Equal("New title", after.Title);
    AssertSameFields(before with { Title = "New title" }, after);
  }

  [Fact]
  public async Task UpdateVacancyAsync_EmptyInput_ChangesNothing()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput());

    Assert.Empty(result.Changes);
    Assert.Empty(result.Warnings);
    AssertSameFields(before, await DetailsAsync(before.Id));
  }

  [Fact]
  public async Task UpdateVacancyAsync_BlankValues_ChangeNothing()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(
      Url: " ",
      Title: "  ",
      CompanyName: " ",
      CompanyWebsite: "",
      Role: "",
      Location: " ",
      WorkFormat: WorkFormat.None,
      Language: "",
      SalaryCurrency: " ",
      Description: "   ",
      JobBoard: "",
      Platforms: [],
      Engines: [],
      ClearFields: []));

    Assert.Empty(result.Changes);
    Assert.Empty(result.Warnings);
    AssertSameFields(before, await DetailsAsync(before.Id));
  }

  [Fact]
  public async Task UpdateVacancyAsync_SameValuesAsStored_ReportsNoChanges()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(
      Url: DefaultUrl + "/",
      Title: "  Old title ",
      CompanyName: "Pixel Forge",
      Role: "unity developer",
      Location: "serbia",
      WorkFormat: WorkFormat.Remote,
      Language: "en",
      SalaryMin: 3000,
      SalaryMax: 5000,
      SalaryCurrency: "usd",
      Description: "Old description",
      JobBoard: "first board",
      Platforms: ["pc"],
      Engines: ["godot"]));

    Assert.Empty(result.Changes);
    Assert.Empty(result.Warnings);
    AssertSameFields(before, await DetailsAsync(before.Id));
  }

  [Fact]
  public async Task UpdateVacancyAsync_OneRealAndOneSameValue_ListsOnlyTheRealChange()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Title: "Old title", Description: "New description"));

    var change = Assert.Single(result.Changes);
    Assert.Equal(new VacancyFieldChange(VacancyField.Description, "Old description", "New description"), change);
  }

  [Fact]
  public async Task UpdateVacancyAsync_NewUrl_StoresNormalizedUrlAndReportsOldAndNew()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Url: "HTTPS://Example.com/jobs/2/"));

    var stored = (await DetailsAsync(before.Id)).Url;
    Assert.Equal(Karajob.Domain.Normalization.Normalize.VacancyUrl("HTTPS://Example.com/jobs/2/"), stored);
    Assert.Equal(new VacancyFieldChange(VacancyField.Url, DefaultUrl, stored), Assert.Single(result.Changes));
  }

  [Fact]
  public async Task UpdateVacancyAsync_NewTitle_ReportsOldAndNewTitle()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Title: "New title"));

    Assert.Equal(new VacancyFieldChange(VacancyField.Title, "Old title", "New title"), Assert.Single(result.Changes));
  }

  [Fact]
  public async Task UpdateVacancyAsync_NewRole_ReportsRoleNames()
  {
    var vacancy = await Service.CreateAsync(Input(title: "T", roleId: SeedData.UnityDeveloperRoleId));

    var result = await UpdateAsync(vacancy.Id, new VacancyUpdateInput(Role: "unreal developer"));

    Assert.Equal(SeedData.UnrealDeveloperRoleId, (await DetailsAsync(vacancy.Id)).RoleId);
    Assert.Equal(
      new VacancyFieldChange(VacancyField.Role, "Unity Developer", "Unreal Developer"),
      Assert.Single(result.Changes));
  }

  [Fact]
  public async Task UpdateVacancyAsync_NewLocation_ReportsLocationNames()
  {
    var vacancy = await Service.CreateAsync(Input(title: "T", locationId: SeedData.SerbiaLocationId));

    var result = await UpdateAsync(vacancy.Id, new VacancyUpdateInput(Location: "eu"));

    Assert.Equal(SeedData.EuLocationId, (await DetailsAsync(vacancy.Id)).LocationId);
    Assert.Equal(new VacancyFieldChange(VacancyField.Location, "Serbia", "EU"), Assert.Single(result.Changes));
  }

  [Fact]
  public async Task UpdateVacancyAsync_EmptyCard_FillsEveryFieldAndReportsEachWithNoOldValue()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("First Board", "https://first.example/jobs", null));
    var companyId = await CreatePixelForgeAsync();
    var vacancy = await Service.CreateAsync(Input());

    var result = await UpdateAsync(vacancy.Id, new VacancyUpdateInput(
      Title: "Senior Unity Developer",
      CompanyName: "Pixel Forge",
      Role: "Unity Developer",
      Location: "Serbia",
      WorkFormat: WorkFormat.Hybrid,
      Language: "en",
      SalaryMin: 700,
      SalaryMax: 900,
      SalaryCurrency: "EUR",
      Description: "Build games",
      JobBoard: "First Board",
      Platforms: ["PC", "Mobile"],
      Engines: ["Godot"]));

    Assert.Empty(result.Warnings);
    var stored = await DetailsAsync(vacancy.Id);
    Assert.Equal("Senior Unity Developer", stored.Title);
    Assert.Equal(companyId, stored.CompanyId);
    Assert.Equal(SeedData.UnityDeveloperRoleId, stored.RoleId);
    Assert.Equal(SeedData.SerbiaLocationId, stored.LocationId);
    Assert.Equal(WorkFormat.Hybrid, stored.WorkFormat);
    Assert.Equal(SeedData.EnglishLanguageId, stored.LanguageId);
    Assert.Equal(700, stored.SalaryMin);
    Assert.Equal(900, stored.SalaryMax);
    Assert.Equal("EUR", stored.SalaryCurrency);
    Assert.Equal("Build games", stored.Description);
    Assert.Equal(board.Id, stored.JobBoardId);
    Assert.Equal(new[] { SeedData.PcPlatformId, SeedData.MobilePlatformId }.Order(), stored.PlatformIds.Order());
    Assert.Equal([SeedData.GodotEngineId], stored.EngineIds);
    Assert.Equal(
      [
        VacancyField.Title, VacancyField.Company, VacancyField.Role, VacancyField.Location, VacancyField.WorkFormat,
        VacancyField.Language, VacancyField.Salary, VacancyField.Description, VacancyField.JobBoard, VacancyField.Platforms,
        VacancyField.Engines,
      ],
      result.Changes.Select(c => c.Field).Order());
    Assert.All(result.Changes, c => Assert.True(string.IsNullOrEmpty(c.OldValue), $"{c.Field} old value: {c.OldValue}"));
    Assert.All(result.Changes, c => Assert.False(string.IsNullOrWhiteSpace(c.NewValue), $"{c.Field} has no new value"));
    Assert.Equal("Pixel Forge", NewValueOf(result, VacancyField.Company));
    Assert.Equal("First Board", NewValueOf(result, VacancyField.JobBoard));
    Assert.Contains("Hybrid", NewValueOf(result, VacancyField.WorkFormat), StringComparison.OrdinalIgnoreCase);
    Assert.Contains("700", NewValueOf(result, VacancyField.Salary));
    Assert.Contains("900", NewValueOf(result, VacancyField.Salary));
    Assert.Contains("EUR", NewValueOf(result, VacancyField.Salary));
    Assert.Contains("PC", NewValueOf(result, VacancyField.Platforms));
    Assert.Contains("Mobile", NewValueOf(result, VacancyField.Platforms));
    Assert.Contains("Godot", NewValueOf(result, VacancyField.Engines));
  }

  [Theory]
  [InlineData("en")]
  [InlineData("English")]
  public async Task UpdateVacancyAsync_LanguageByCodeOrName_ChangesLanguage(string language)
  {
    var vacancy = await Service.CreateAsync(Input(title: "T", languageId: SeedData.RussianLanguageId));

    var result = await UpdateAsync(vacancy.Id, new VacancyUpdateInput(Language: language));

    Assert.Equal(SeedData.EnglishLanguageId, (await DetailsAsync(vacancy.Id)).LanguageId);
    Assert.Equal(VacancyField.Language, Assert.Single(result.Changes).Field);
  }

  [Fact]
  public async Task UpdateVacancyAsync_UnknownRole_KeepsRoleAndWarnsWithValueAndKnownNames()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Role: "Wizard Supreme"));

    Assert.Empty(result.Changes);
    var warning = Assert.Single(result.Warnings);
    Assert.Contains("Wizard Supreme", warning);
    Assert.Contains("Unreal Developer", warning);
    AssertSameFields(before, await DetailsAsync(before.Id));
  }

  [Fact]
  public async Task UpdateVacancyAsync_UnknownLocation_KeepsLocationAndWarns()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Location: "Atlantis"));

    Assert.Empty(result.Changes);
    Assert.Contains("Atlantis", Assert.Single(result.Warnings));
    AssertSameFields(before, await DetailsAsync(before.Id));
  }

  [Fact]
  public async Task UpdateVacancyAsync_UnknownLanguage_KeepsLanguageAndWarns()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Language: "Klingon"));

    Assert.Empty(result.Changes);
    Assert.Contains("Klingon", Assert.Single(result.Warnings));
    AssertSameFields(before, await DetailsAsync(before.Id));
  }

  [Fact]
  public async Task UpdateVacancyAsync_UnknownJobBoard_KeepsJobBoardAndWarnsWithValueAndKnownNames()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(JobBoard: "Nowhere Jobs"));

    Assert.Empty(result.Changes);
    var warning = Assert.Single(result.Warnings);
    Assert.Contains("Nowhere Jobs", warning);
    Assert.Contains("First Board", warning);
    AssertSameFields(before, await DetailsAsync(before.Id));
  }

  [Fact]
  public async Task UpdateVacancyAsync_OtherJobBoard_ReportsBoardNames()
  {
    var before = await CreateFilledAsync();
    var second = await JobBoards.CreateAsync(new JobBoardInput("Second Board", "https://second.example/jobs", null));

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(JobBoard: "  second   board "));

    Assert.Equal(second.Id, (await DetailsAsync(before.Id)).JobBoardId);
    Assert.Equal(
      new VacancyFieldChange(VacancyField.JobBoard, "First Board", "Second Board"),
      Assert.Single(result.Changes));
  }

  [Fact]
  public async Task UpdateVacancyAsync_UnknownValueWithValidChange_AppliesTheValidChange()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Title: "New title", Role: "Wizard Supreme"));

    Assert.Equal(VacancyField.Title, Assert.Single(result.Changes).Field);
    Assert.Contains(result.Warnings, w => w.Contains("Wizard Supreme"));
    var after = await DetailsAsync(before.Id);
    Assert.Equal("New title", after.Title);
    Assert.Equal(before.RoleId, after.RoleId);
  }

  [Fact]
  public async Task UpdateVacancyAsync_UndefinedWorkFormat_KeepsWorkFormatAndWarns()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(WorkFormat: (WorkFormat)99));

    Assert.Empty(result.Changes);
    Assert.Contains("99", Assert.Single(result.Warnings));
    Assert.Equal(WorkFormat.Remote, (await DetailsAsync(before.Id)).WorkFormat);
  }

  [Fact]
  public async Task UpdateVacancyAsync_Platforms_ReplaceTheWholeList()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Platforms: ["Mobile", "Consoles"]));

    Assert.Equal(
      new[] { SeedData.MobilePlatformId, SeedData.ConsolesPlatformId }.Order(),
      (await DetailsAsync(before.Id)).PlatformIds.Order());
    var change = Assert.Single(result.Changes);
    Assert.Equal(VacancyField.Platforms, change.Field);
    Assert.Contains("PC", change.OldValue);
    Assert.Contains("Mobile", change.NewValue);
    Assert.Contains("Consoles", change.NewValue);
    Assert.DoesNotContain("PC", change.NewValue);
  }

  [Fact]
  public async Task UpdateVacancyAsync_Engines_ReplaceTheWholeList()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Engines: ["defold"]));

    Assert.Equal([SeedData.DefoldEngineId], (await DetailsAsync(before.Id)).EngineIds);
    var change = Assert.Single(result.Changes);
    Assert.Equal(VacancyField.Engines, change.Field);
    Assert.Contains("Godot", change.OldValue);
    Assert.Contains("Defold", change.NewValue);
  }

  [Fact]
  public async Task UpdateVacancyAsync_SamePlatformsInOtherOrder_ReportsNoChange()
  {
    var vacancy = await Service.CreateAsync(Input(title: "T", platformIds: [SeedData.PcPlatformId, SeedData.MobilePlatformId]));

    var result = await UpdateAsync(vacancy.Id, new VacancyUpdateInput(Platforms: ["Mobile", "PC", "pc"]));

    Assert.Empty(result.Changes);
    Assert.Empty(result.Warnings);
  }

  [Fact]
  public async Task UpdateVacancyAsync_AnyUnknownPlatform_KeepsListAndWarns()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Platforms: ["Mobile", "Toaster"]));

    Assert.Empty(result.Changes);
    Assert.Contains("Toaster", Assert.Single(result.Warnings));
    Assert.Equal([SeedData.PcPlatformId], (await DetailsAsync(before.Id)).PlatformIds);
  }

  [Fact]
  public async Task UpdateVacancyAsync_AnyUnknownEngine_KeepsListAndWarns()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Engines: ["Defold", "SteamPunkEngine"]));

    Assert.Empty(result.Changes);
    Assert.Contains("SteamPunkEngine", Assert.Single(result.Warnings));
    Assert.Equal([SeedData.GodotEngineId], (await DetailsAsync(before.Id)).EngineIds);
  }

  [Fact]
  public async Task UpdateVacancyAsync_OnlySalaryMin_ReplacesTheWholeSalary()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(SalaryMin: 700, SalaryCurrency: "eur"));

    var after = await DetailsAsync(before.Id);
    Assert.Equal(700, after.SalaryMin);
    Assert.Null(after.SalaryMax);
    Assert.Equal("EUR", after.SalaryCurrency);
    var change = Assert.Single(result.Changes);
    Assert.Equal(VacancyField.Salary, change.Field);
    Assert.Contains("USD", change.OldValue);
    Assert.Contains("EUR", change.NewValue);
    Assert.Contains("700", change.NewValue);
  }

  [Fact]
  public async Task UpdateVacancyAsync_OnlySalaryMax_ReplacesTheWholeSalary()
  {
    var before = await CreateFilledAsync();

    await UpdateAsync(before.Id, new VacancyUpdateInput(SalaryMax: 900, SalaryCurrency: "USD"));

    var after = await DetailsAsync(before.Id);
    Assert.Null(after.SalaryMin);
    Assert.Equal(900, after.SalaryMax);
    Assert.Equal("USD", after.SalaryCurrency);
  }

  [Fact]
  public async Task UpdateVacancyAsync_SalaryWithoutCurrency_KeepsSalaryAndWarns()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(SalaryMin: 700));

    Assert.Empty(result.Changes);
    Assert.Single(result.Warnings);
    AssertSameFields(before, await DetailsAsync(before.Id));
  }

  [Fact]
  public async Task UpdateVacancyAsync_UnknownCurrency_KeepsSalaryAndWarnsWithCode()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(SalaryMin: 700, SalaryCurrency: "XYZ"));

    Assert.Empty(result.Changes);
    Assert.Contains("XYZ", Assert.Single(result.Warnings));
    AssertSameFields(before, await DetailsAsync(before.Id));
  }

  [Fact]
  public async Task UpdateVacancyAsync_InvertedSalaryRange_KeepsSalaryAndWarns()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(SalaryMin: 900, SalaryMax: 700, SalaryCurrency: "USD"));

    Assert.Empty(result.Changes);
    Assert.Single(result.Warnings);
    AssertSameFields(before, await DetailsAsync(before.Id));
  }

  [Fact]
  public async Task UpdateVacancyAsync_CurrencyAlone_ChangesNothingAndWarns()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(SalaryCurrency: "EUR"));

    Assert.Empty(result.Changes);
    Assert.Single(result.Warnings);
    AssertSameFields(before, await DetailsAsync(before.Id));
  }

  [Fact]
  public async Task UpdateVacancyAsync_ExistingCompany_LinksItAndReportsCompanyNames()
  {
    var before = await CreateFilledAsync();
    var other = await Companies.CreateAsync(new CompanyInput("moon-games", "Moon Games", null, null, [], [], []));

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(CompanyName: "Moon Games"));

    Assert.Equal(other.Id, (await DetailsAsync(before.Id)).CompanyId);
    Assert.Equal(
      new VacancyFieldChange(VacancyField.Company, "Pixel Forge", "Moon Games"),
      Assert.Single(result.Changes));
    Assert.Empty(result.Warnings);
  }

  [Fact]
  public async Task UpdateVacancyAsync_NewCompanyName_CreatesCompanyNeedingReviewAndWarns()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(CompanyName: "Brand New Studio"));

    var company = await Companies.FindBySlugAsync("brand-new-studio");
    Assert.NotNull(company);
    Assert.True(company.NeedsReview);
    Assert.Equal(company.Id, (await DetailsAsync(before.Id)).CompanyId);
    Assert.Contains(result.Warnings, w => w.Contains("Brand New Studio"));
  }

  [Fact]
  public async Task UpdateVacancyAsync_CompanyMatchedByWebsiteDomain_LinksItWithoutEditingIt()
  {
    var companyId = await CreatePixelForgeAsync();
    var vacancy = await Service.CreateAsync(Input(title: "T"));

    await UpdateAsync(vacancy.Id, new VacancyUpdateInput(
      CompanyName: "Pixel Forge Studios Ltd", CompanyWebsite: PixelWebsite + "/careers"));

    Assert.Equal(companyId, (await DetailsAsync(vacancy.Id)).CompanyId);
    var company = await Companies.FindBySlugAsync("pixel-forge");
    Assert.NotNull(company);
    Assert.Equal("Pixel Forge", company.Name);
    Assert.Equal(PixelWebsite, company.Website);
    Assert.False(company.NeedsReview);
    Assert.Null(await Companies.FindBySlugAsync("pixel-forge-studios-ltd"));
  }

  [Fact]
  public async Task UpdateVacancyAsync_CompanyCannotBeMatched_KeepsCurrentCompanyAndWarns()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(
      CompanyName: "Pixel Forge", CompanyWebsite: "https://other-pixel.example"));

    Assert.Empty(result.Changes);
    Assert.Contains(result.Warnings, w => w.Contains("Pixel Forge"));
    Assert.Equal(before.CompanyId, (await DetailsAsync(before.Id)).CompanyId);
  }

  [Fact]
  public async Task UpdateVacancyAsync_WebsiteWithoutCompanyName_KeepsCompanyAndWarns()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(CompanyWebsite: "https://lonely.example"));

    Assert.Empty(result.Changes);
    Assert.Contains("https://lonely.example", Assert.Single(result.Warnings));
    Assert.Equal(before.CompanyId, (await DetailsAsync(before.Id)).CompanyId);
  }

  [Theory]
  [InlineData(VacancyField.Title)]
  [InlineData(VacancyField.Company)]
  [InlineData(VacancyField.Role)]
  [InlineData(VacancyField.Location)]
  [InlineData(VacancyField.WorkFormat)]
  [InlineData(VacancyField.Language)]
  [InlineData(VacancyField.Salary)]
  [InlineData(VacancyField.Description)]
  [InlineData(VacancyField.JobBoard)]
  [InlineData(VacancyField.Platforms)]
  [InlineData(VacancyField.Engines)]
  public async Task UpdateVacancyAsync_ClearField_EmptiesOnlyThatField(VacancyField field)
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(ClearFields: [field]));

    var change = Assert.Single(result.Changes);
    Assert.Equal(field, change.Field);
    Assert.False(string.IsNullOrWhiteSpace(change.OldValue));
    Assert.True(string.IsNullOrEmpty(change.NewValue));
    Assert.Empty(result.Warnings);
    var expected = field switch
    {
      VacancyField.Title => before with { Title = null },
      VacancyField.Company => before with { CompanyId = null },
      VacancyField.Role => before with { RoleId = null },
      VacancyField.Location => before with { LocationId = null },
      VacancyField.WorkFormat => before with { WorkFormat = null },
      VacancyField.Language => before with { LanguageId = null },
      VacancyField.Salary => before with { SalaryMin = null, SalaryMax = null, SalaryCurrency = null },
      VacancyField.Description => before with { Description = null },
      VacancyField.JobBoard => before with { JobBoardId = null },
      VacancyField.Platforms => before with { PlatformIds = [] },
      VacancyField.Engines => before with { EngineIds = [] },
      _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };
    AssertSameFields(expected, await DetailsAsync(before.Id));
  }

  [Fact]
  public async Task UpdateVacancyAsync_ClearAlreadyEmptyField_ReportsNoChange()
  {
    var vacancy = await Service.CreateAsync(Input(title: "T"));

    var result = await UpdateAsync(vacancy.Id, new VacancyUpdateInput(
      ClearFields: [VacancyField.Company, VacancyField.Salary, VacancyField.Platforms]));

    Assert.Empty(result.Changes);
  }

  [Fact]
  public async Task UpdateVacancyAsync_ClearOneFieldAndSetAnother_DoesBoth()
  {
    var before = await CreateFilledAsync();

    var result = await UpdateAsync(before.Id, new VacancyUpdateInput(Title: "New title", ClearFields: [VacancyField.Salary]));

    Assert.Equal([VacancyField.Title, VacancyField.Salary], result.Changes.Select(c => c.Field).Order());
    var after = await DetailsAsync(before.Id);
    Assert.Equal("New title", after.Title);
    Assert.Null(after.SalaryMin);
  }

  [Fact]
  public async Task UpdateVacancyAsync_ClearUrl_ThrowsValidationAndSavesNothing()
  {
    var before = await CreateFilledAsync();

    await Assert.ThrowsAsync<ValidationFailedException>(() => UpdateAsync(before.Id, new VacancyUpdateInput(
      Title: "New title", CompanyName: "Brand New Studio", ClearFields: [VacancyField.Url])));

    await AssertNothingSavedAsync(before);
  }

  [Theory]
  [InlineData(VacancyField.Title)]
  [InlineData(VacancyField.Company)]
  [InlineData(VacancyField.Role)]
  [InlineData(VacancyField.Location)]
  [InlineData(VacancyField.WorkFormat)]
  [InlineData(VacancyField.Language)]
  [InlineData(VacancyField.Salary)]
  [InlineData(VacancyField.Description)]
  [InlineData(VacancyField.JobBoard)]
  [InlineData(VacancyField.Platforms)]
  [InlineData(VacancyField.Engines)]
  public async Task UpdateVacancyAsync_FieldBothSetAndCleared_ThrowsValidationAndSavesNothing(VacancyField field)
  {
    var before = await CreateFilledAsync();
    var input = field switch
    {
      VacancyField.Title => new VacancyUpdateInput(Title: "New title"),
      VacancyField.Company => new VacancyUpdateInput(CompanyName: "Brand New Studio"),
      VacancyField.Role => new VacancyUpdateInput(Role: "Unreal Developer"),
      VacancyField.Location => new VacancyUpdateInput(Location: "EU"),
      VacancyField.WorkFormat => new VacancyUpdateInput(WorkFormat: WorkFormat.Hybrid),
      VacancyField.Language => new VacancyUpdateInput(Language: "ru"),
      VacancyField.Salary => new VacancyUpdateInput(SalaryMin: 700, SalaryCurrency: "EUR"),
      VacancyField.Description => new VacancyUpdateInput(Description: "New description"),
      VacancyField.JobBoard => new VacancyUpdateInput(JobBoard: "First Board"),
      VacancyField.Platforms => new VacancyUpdateInput(Platforms: ["Mobile"]),
      VacancyField.Engines => new VacancyUpdateInput(Engines: ["Defold"]),
      _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };

    await Assert.ThrowsAsync<ValidationFailedException>(() => UpdateAsync(before.Id, input with { ClearFields = [field] }));

    await AssertNothingSavedAsync(before);
  }

  [Theory]
  [InlineData("not a url")]
  [InlineData("ftp://example.com/jobs/1")]
  public async Task UpdateVacancyAsync_InvalidUrl_ThrowsValidationAndSavesNothing(string url)
  {
    var before = await CreateFilledAsync();

    await Assert.ThrowsAsync<ValidationFailedException>(() => UpdateAsync(before.Id, new VacancyUpdateInput(
      Url: url, Title: "New title", CompanyName: "Brand New Studio")));

    await AssertNothingSavedAsync(before);
  }

  [Fact]
  public async Task UpdateVacancyAsync_UrlOfAnotherVacancy_ThrowsValidationAndSavesNothing()
  {
    var before = await CreateFilledAsync();
    await Service.CreateAsync(Input(OtherUrl, title: "Other"));

    await Assert.ThrowsAsync<ValidationFailedException>(() => UpdateAsync(before.Id, new VacancyUpdateInput(
      Url: OtherUrl + "/", Title: "New title", CompanyName: "Brand New Studio")));

    await AssertNothingSavedAsync(before);
  }

  [Fact]
  public async Task UpdateVacancyAsync_UrlOfAnotherProfilesVacancy_IsAccepted()
  {
    var vacancy = await Service.CreateAsync(Input(title: "T"));
    var other = await CreateOtherProfileAsync();
    await ServiceFor(other).CreateAsync(Input(OtherUrl, title: "Theirs"));

    await UpdateAsync(vacancy.Id, new VacancyUpdateInput(Url: OtherUrl));

    Assert.Equal(OtherUrl, (await DetailsAsync(vacancy.Id)).Url);
  }

  [Fact]
  public async Task UpdateVacancyAsync_RoleNotFittingMatchedTrack_ThrowsValidationAndCreatesNoCompany()
  {
    var trackId = await CreateTrackAsync("Unity", roleId: SeedData.UnityDeveloperRoleId);
    var vacancy = await Service.CreateAsync(Input(title: "Old title", roleId: SeedData.UnityDeveloperRoleId, trackIds: [trackId]));
    var before = await DetailsAsync(vacancy.Id);

    await Assert.ThrowsAsync<ValidationFailedException>(() => UpdateAsync(vacancy.Id, new VacancyUpdateInput(
      Title: "New title", Role: "Unreal Developer", CompanyName: "Brand New Studio")));

    await AssertNothingSavedAsync(before);
  }

  [Fact]
  public async Task UpdateVacancyAsync_RoleAmongTrackAdditionalRoles_IsAccepted()
  {
    var trackId = await CreateTrackAsync(
      "Unity", roleId: SeedData.UnityDeveloperRoleId, additionalRoleIds: [SeedData.UnrealDeveloperRoleId]);
    var vacancy = await Service.CreateAsync(Input(title: "T", roleId: SeedData.UnityDeveloperRoleId, trackIds: [trackId]));

    await UpdateAsync(vacancy.Id, new VacancyUpdateInput(Role: "Unreal Developer"));

    Assert.Equal(SeedData.UnrealDeveloperRoleId, (await DetailsAsync(vacancy.Id)).RoleId);
  }

  [Fact]
  public async Task UpdateVacancyAsync_RoleNotFittingOnlyTheAppliedTrack_IsAccepted()
  {
    var trackId = await CreateTrackAsync("Unity", roleId: SeedData.UnityDeveloperRoleId);
    var id = await CreateOnBoardAsync(VacancyStage.Applied, trackId);

    await UpdateAsync(id, new VacancyUpdateInput(Role: "Unreal Developer"));

    Assert.Equal(SeedData.UnrealDeveloperRoleId, (await DetailsAsync(id)).RoleId);
  }

  [Fact]
  public async Task UpdateVacancyAsync_RoleNotFittingAMatchedTrackBesidesTheAppliedOne_ThrowsValidation()
  {
    var applied = await CreateTrackAsync("Unity", roleId: SeedData.UnityDeveloperRoleId);
    var other = await CreateTrackAsync("Unity EU", roleId: SeedData.UnityDeveloperRoleId);
    var id = await CreateOnBoardAsync(VacancyStage.Applied, applied);
    await MutateAsync(id, v => v.SetMatch(other, null, null, MatchAuthor.Human));

    await Assert.ThrowsAsync<ValidationFailedException>(() => UpdateAsync(id, new VacancyUpdateInput(Role: "Unreal Developer")));

    Assert.Null((await DetailsAsync(id)).RoleId);
  }

  [Theory]
  [InlineData(VacancyStage.Targeted)]
  [InlineData(VacancyStage.Preparing)]
  [InlineData(VacancyStage.Applied)]
  [InlineData(VacancyStage.Interviewing)]
  [InlineData(VacancyStage.Closed)]
  public async Task UpdateVacancyAsync_VacancyOnBoard_UpdatesWithoutChangingStageOrTimeline(VacancyStage stage)
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(stage, trackId);
    var before = await LoadAsync(id);

    await UpdateAsync(id, new VacancyUpdateInput(Title: "New title"));

    var after = await LoadAsync(id);
    Assert.Equal("New title", after.Title);
    Assert.Equal(stage, after.Stage);
    Assert.Equal(before.Events.Select(e => e.Id).Order(), after.Events.Select(e => e.Id).Order());
  }

  [Fact]
  public async Task UpdateVacancyAsync_DismissedVacancy_UpdatesWithoutChangingStageOrTimeline()
  {
    var vacancy = await Service.CreateAsync(Input(title: "Old title"));
    await Service.DismissAsync(vacancy.Id, new DismissInput(DismissReason.Other, null));
    var before = await LoadAsync(vacancy.Id);

    await UpdateAsync(vacancy.Id, new VacancyUpdateInput(Title: "New title"));

    var after = await LoadAsync(vacancy.Id);
    Assert.Equal("New title", after.Title);
    Assert.Equal(VacancyStage.Dismissed, after.Stage);
    Assert.Equal(DismissReason.Other, after.DismissReason);
    Assert.Equal(before.Events.Count, after.Events.Count);
  }

  [Fact]
  public async Task UpdateVacancyAsync_ManyFields_LeavesNotesMatchesDraftSourceAndStageUntouched()
  {
    var trackId = await CreateTrackAsync("Unity", roleId: SeedData.UnityDeveloperRoleId);
    var vacancy = await Service.CreateAsync(Input(title: "Old title", trackIds: [trackId], notes: "My notes"));
    await MutateAsync(vacancy.Id, v => v.CoverLetterDraft = "My draft");
    await Service.SetMatchAsync(vacancy.Id, trackId, 77, "Good fit");

    await UpdateAsync(vacancy.Id, new VacancyUpdateInput(
      Title: "New title", Role: "Unity Developer", Description: "New description", Platforms: ["PC"]));

    var after = await LoadAsync(vacancy.Id);
    Assert.Equal("New title", after.Title);
    Assert.Equal("My notes", after.Notes);
    Assert.Equal("My draft", after.CoverLetterDraft);
    Assert.Equal(VacancyStage.Inbox, after.Stage);
    Assert.Equal(VacancySource.Manual, after.Source);
    var match = Assert.Single(after.Matches);
    Assert.Equal(trackId, match.TrackId);
    Assert.Equal(77, match.Score);
    Assert.Equal("Good fit", match.Rationale);
    Assert.Equal(MatchAuthor.Ai, match.MatchedBy);
    Assert.Empty(after.Events);
  }

  [Fact]
  public async Task UpdateVacancyAsync_UnknownId_ThrowsKeyNotFoundAndCreatesNoCompany()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(
      () => UpdateAsync(Guid.NewGuid(), new VacancyUpdateInput(CompanyName: "Brand New Studio")));

    Assert.Null(await Companies.FindBySlugAsync("brand-new-studio"));
  }

  [Fact]
  public async Task UpdateVacancyAsync_AnotherProfilesVacancy_ThrowsKeyNotFoundAndChangesNothing()
  {
    var other = await CreateOtherProfileAsync();
    var theirs = await ServiceFor(other).CreateAsync(Input(title: "Theirs"));

    await Assert.ThrowsAsync<KeyNotFoundException>(
      () => UpdateAsync(theirs.Id, new VacancyUpdateInput(Title: "Hijacked")));

    await using var context = Database.CreateContext(other);
    Assert.Equal("Theirs", (await context.Vacancies.SingleAsync(v => v.Id == theirs.Id)).Title);
  }

  private static string? NewValueOf(VacancyUpdateResult result, VacancyField field)
  {
    return result.Changes.Single(c => c.Field == field).NewValue;
  }

  private static void AssertSameFields(VacancyDetails expected, VacancyDetails actual)
  {
    Assert.Equal(expected.Url, actual.Url);
    Assert.Equal(expected.Title, actual.Title);
    Assert.Equal(expected.CompanyId, actual.CompanyId);
    Assert.Equal(expected.RoleId, actual.RoleId);
    Assert.Equal(expected.LocationId, actual.LocationId);
    Assert.Equal(expected.JobBoardId, actual.JobBoardId);
    Assert.Equal(expected.PlatformIds.Order(), actual.PlatformIds.Order());
    Assert.Equal(expected.EngineIds.Order(), actual.EngineIds.Order());
    Assert.Equal(expected.LanguageId, actual.LanguageId);
    Assert.Equal(expected.WorkFormat, actual.WorkFormat);
    Assert.Equal(expected.SalaryMin, actual.SalaryMin);
    Assert.Equal(expected.SalaryMax, actual.SalaryMax);
    Assert.Equal(expected.SalaryCurrency, actual.SalaryCurrency);
    Assert.Equal(expected.Description, actual.Description);
    Assert.Equal(expected.Notes, actual.Notes);
    Assert.Equal(expected.Stage, actual.Stage);
  }

  private Task<VacancyUpdateResult> UpdateAsync(Guid vacancyId, VacancyUpdateInput input)
  {
    return Ingest.UpdateVacancyAsync(vacancyId, input);
  }

  private async Task<VacancyDetails> DetailsAsync(Guid vacancyId)
  {
    var details = await Service.FindAsync(vacancyId);
    Assert.NotNull(details);
    return details;
  }

  private async Task AssertNothingSavedAsync(VacancyDetails before)
  {
    AssertSameFields(before, await DetailsAsync(before.Id));
    Assert.Null(await Companies.FindBySlugAsync("brand-new-studio"));
  }

  private async Task<Guid> CreatePixelForgeAsync()
  {
    var company = await Companies.CreateAsync(new CompanyInput(
      "pixel-forge", "Pixel Forge", PixelWebsite, null, ["pixelforge.example"], [], []));
    return company.Id;
  }

  private async Task<VacancyDetails> CreateFilledAsync()
  {
    var companyId = await CreatePixelForgeAsync();
    var board = await JobBoards.CreateAsync(new JobBoardInput("First Board", "https://first.example/jobs", null));
    var created = await Service.CreateAsync(Input(
      title: "Old title",
      companyId: companyId,
      roleId: SeedData.UnityDeveloperRoleId,
      locationId: SeedData.SerbiaLocationId,
      jobBoardId: board.Id,
      languageId: SeedData.EnglishLanguageId,
      workFormat: WorkFormat.Remote,
      salaryMin: 3000,
      salaryMax: 5000,
      salaryCurrency: "USD",
      description: "Old description",
      notes: "My notes",
      platformIds: [SeedData.PcPlatformId],
      engineIds: [SeedData.GodotEngineId]));
    return await DetailsAsync(created.Id);
  }

  private async Task<Guid> CreateOtherProfileAsync()
  {
    var other = await TestDbContextFactory.CreateUserService(Database, SeedData.OwnerId, Clock)
      .CreateAsync(new UserInput("Second", "#26a69a"));
    return other.Id;
  }
}
