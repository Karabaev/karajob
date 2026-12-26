using Bunit;
using Karajob.Application.Companies;
using Karajob.Application.Vacancies;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Components.Vacancies;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Vacancies;

public partial class VacancyPageTests
{
  [Fact]
  public async Task Commit_Title_AutosavesTitleAndKeepsUrl()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", title: "Old title"));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-title .inline-text-display").Click();
    cut.Find(".vacancy-title .inline-text-input input").Input("New title");

    cut.Find(".vacancy-title .inline-text-input input").KeyDown(Key.Enter);

    var found = await WaitForVacancyAsync(created.Id, v => v.Title == "New title");
    Assert.Equal("New title", found.Title);
    Assert.Equal("https://example.com/jobs/1", found.Url);
  }

  [Fact]
  public async Task Commit_TitleEscaped_DoesNotAutosave()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", title: "Old title"));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-title .inline-text-display").Click();
    cut.Find(".vacancy-title .inline-text-input input").Input("Discarded");

    cut.Find(".vacancy-title .inline-text-input input").KeyDown(Key.Escape);

    await Task.Delay(300);
    Assert.Equal("Old title", (await Vacancies.FindAsync(created.Id))!.Title);
    Assert.Empty(cut.FindAll(".vacancy-saved"));
  }

  [Fact]
  public async Task Input_ValidUrl_AutosavesUrl()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForElement(".vacancy-url input").Input("https://example.org/careers/7");

    var found = await WaitForVacancyAsync(created.Id, v => v.Url == "https://example.org/careers/7");
    Assert.Equal("https://example.org/careers/7", found.Url);
  }

  [Theory]
  [InlineData("")]
  [InlineData("not a url")]
  public async Task Input_InvalidUrl_ShowsInlineErrorKeepsTypedValueAndStoredUrl(string value)
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForElement(".vacancy-url input").Input(value);

    cut.WaitForAssertion(() =>
    {
      Assert.NotEmpty(cut.FindAll(".vacancy-url .mud-input-error"));
      Assert.Equal(value, cut.Find(".vacancy-url input").GetAttribute("value"));
    });
    await Task.Delay(200);
    Assert.Equal("https://example.com/jobs/1", (await Vacancies.FindAsync(created.Id))!.Url);
  }

  [Fact]
  public async Task Input_ValidUrlAfterInvalidOne_ClearsErrorAndSaves()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-url input").Input("not a url");
    cut.WaitForElement(".vacancy-url .mud-input-error");

    await cut.InvokeAsync(() => cut.Find(".vacancy-url input").Input("https://example.org/fixed"));

    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".vacancy-url .mud-input-error")));
    var found = await WaitForVacancyAsync(created.Id, v => v.Url == "https://example.org/fixed");
    Assert.Equal("https://example.org/fixed", found.Url);
  }

  [Fact]
  public async Task Select_Company_AutosavesCompany()
  {
    var company = await Companies.CreateAsync(new CompanyInput("pixel-forge", "Pixel Forge", null, null, [], [], []));
    var cut = await RenderVacancyPageAsync();

    await SelectCompanyAsync(cut, ToItem(company));

    var found = await WaitForVacancyAsync(RenderedVacancyId, v => v.CompanyId == company.Id);
    Assert.Equal(company.Id, found.CompanyId);
  }

  [Fact]
  public async Task Select_Role_AutosavesRole()
  {
    var cut = await RenderVacancyPageAsync();

    await SelectRoleAsync(cut, SeedData.UnityDeveloperRoleId);

    var found = await WaitForVacancyAsync(RenderedVacancyId, v => v.RoleId == SeedData.UnityDeveloperRoleId);
    Assert.Equal(SeedData.UnityDeveloperRoleId, found.RoleId);
  }

  [Fact]
  public async Task Select_Language_AutosavesLanguage()
  {
    var cut = await RenderVacancyPageAsync();
    var select = cut.FindComponents<MudAutocomplete<Guid?>>().Single(c => c.Instance.Class!.Contains("vacancy-language"));

    await cut.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync(SeedData.EnglishLanguageId));

    var found = await WaitForVacancyAsync(RenderedVacancyId, v => v.LanguageId == SeedData.EnglishLanguageId);
    Assert.Equal(SeedData.EnglishLanguageId, found.LanguageId);
  }

  [Fact]
  public async Task Check_WorkFormats_AutosavesCombinedFlags()
  {
    var cut = await RenderVacancyPageAsync();

    await cut.InvokeAsync(() => FormatBox(cut, "vacancy-format-remote").Instance.ValueChanged.InvokeAsync(true));
    await WaitForVacancyAsync(RenderedVacancyId, v => v.WorkFormat == WorkFormat.Remote);
    await cut.InvokeAsync(() => FormatBox(cut, "vacancy-format-hybrid").Instance.ValueChanged.InvokeAsync(true));

    var found = await WaitForVacancyAsync(RenderedVacancyId, v => v.WorkFormat == (WorkFormat.Remote | WorkFormat.Hybrid));
    Assert.Equal(WorkFormat.Remote | WorkFormat.Hybrid, found.WorkFormat);
  }

  [Fact]
  public async Task Uncheck_WorkFormat_AutosavesRemainingFlags()
  {
    var created = await Vacancies.CreateAsync(
      Input("https://example.com/jobs/1") with { WorkFormat = WorkFormat.Remote | WorkFormat.Hybrid });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-format-remote");

    await cut.InvokeAsync(() => FormatBox(cut, "vacancy-format-remote").Instance.ValueChanged.InvokeAsync(false));

    var found = await WaitForVacancyAsync(created.Id, v => v.WorkFormat == WorkFormat.Hybrid);
    Assert.Equal(WorkFormat.Hybrid, found.WorkFormat);
  }

  [Fact]
  public async Task Change_SalaryMaxBelowMin_ShowsInlineErrorKeepsTypedValueAndStoresNothing()
  {
    var created = await Vacancies.CreateAsync(
      Input("https://example.com/jobs/1") with { SalaryMin = 5000, SalaryCurrency = "RUB" });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-salary-max");

    await cut.InvokeAsync(() => SalaryMaxField(cut).Instance.ValueChanged.InvokeAsync(3000L));

    cut.WaitForAssertion(() =>
    {
      Assert.NotEmpty(cut.FindAll(".vacancy-salary-max .mud-input-error"));
      Assert.Equal(3000L, SalaryMaxField(cut).Instance.Value);
    });
    var found = await Vacancies.FindAsync(created.Id);
    Assert.Null(found!.SalaryMax);
    Assert.Equal(5000, found.SalaryMin);
  }

  [Theory]
  [InlineData("vacancy-salary-min")]
  [InlineData("vacancy-salary-max")]
  [InlineData("vacancy-salary-currency")]
  public async Task Blur_InvalidSalaryRange_KeepsErrorUntilCorrected(string field)
  {
    var created = await Vacancies.CreateAsync(
      Input("https://example.com/jobs/1") with { SalaryMin = 5000, SalaryCurrency = "RUB" });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-salary-max input").Change("3000");
    cut.WaitForElement($".{field} .mud-input-error");

    cut.Find($".{field} input").Blur();

    Assert.NotEmpty(cut.FindAll($".{field} .mud-input-error"));

    cut.Find(".vacancy-salary-max input").Change("7000");
    cut.Find(".vacancy-salary-max input").Blur();

    await WaitForVacancyAsync(created.Id, v => v.SalaryMax == 7000);
    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll($".{field} .mud-input-error")));
  }

  [Fact]
  public async Task Select_TrackOfAnotherRole_ShowsInlineErrorKeepsSelectionAndStoresNothing()
  {
    var unity = await CreateTrackAsync("Unity one");
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", roleId: SeedData.UnrealDeveloperRoleId));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-tracks");

    await cut.InvokeAsync(() => TracksSelect(cut).Instance.SelectedValuesChanged.InvokeAsync([unity]));

    cut.WaitForAssertion(() =>
    {
      Assert.NotEmpty(cut.FindAll(".vacancy-tracks .mud-input-error"));
      Assert.Equal([unity], TracksSelect(cut).Instance.SelectedValues!);
    });
    Assert.Empty((await Vacancies.FindAsync(created.Id))!.TrackIds);
  }

  [Fact]
  public async Task Select_Track_AutosavesTrackIds()
  {
    var unity = await CreateTrackAsync("Unity one");
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", roleId: SeedData.UnityDeveloperRoleId));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-tracks");

    await cut.InvokeAsync(() => TracksSelect(cut).Instance.SelectedValuesChanged.InvokeAsync([unity]));

    var found = await WaitForVacancyAsync(created.Id, v => v.TrackIds.Contains(unity));
    Assert.Equal([unity], found.TrackIds);
  }

  [Fact]
  public async Task Select_TrackInHeader_IsPlacedInHeaderNotInColumns()
  {
    var cut = await RenderVacancyPageAsync();

    Assert.NotNull(cut.Find(".vacancy-header .vacancy-tracks"));
    Assert.Empty(cut.FindAll(".vacancy-main .vacancy-tracks, .vacancy-side .vacancy-tracks"));
  }

  [Fact]
  public async Task Autosave_OneFieldChanged_KeepsEveryOtherStoredField()
  {
    var company = await Companies.CreateAsync(new CompanyInput("pixel-forge", "Pixel Forge", null, null, [], [], []));
    var trackId = await CreateTrackAsync("Unity one");
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", company.Id, SeedData.UnityDeveloperRoleId, [trackId], "Old title") with
    {
      LocationId = SeedData.SerbiaLocationId,
      PlatformIds = [SeedData.PcPlatformId],
      EngineIds = [SeedData.UnityEngineId],
      LanguageId = SeedData.EnglishLanguageId,
      WorkFormat = WorkFormat.Hybrid,
      SalaryMin = 3000,
      SalaryMax = 5000,
      SalaryCurrency = "EUR",
      Description = "saved description",
      Notes = "saved notes",
      CoverLetterDraft = "saved draft",
    });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-title .inline-text-display").Click();
    cut.Find(".vacancy-title .inline-text-input input").Input("New title");

    cut.Find(".vacancy-title .inline-text-input input").KeyDown(Key.Enter);

    var found = await WaitForVacancyAsync(created.Id, v => v.Title == "New title");
    Assert.Equal(created.Url, found.Url);
    Assert.Equal(company.Id, found.CompanyId);
    Assert.Equal(SeedData.UnityDeveloperRoleId, found.RoleId);
    Assert.Equal(SeedData.SerbiaLocationId, found.LocationId);
    Assert.Equal([SeedData.PcPlatformId], found.PlatformIds);
    Assert.Equal([SeedData.UnityEngineId], found.EngineIds);
    Assert.Equal(SeedData.EnglishLanguageId, found.LanguageId);
    Assert.Equal(WorkFormat.Hybrid, found.WorkFormat);
    Assert.Equal(3000, found.SalaryMin);
    Assert.Equal(5000, found.SalaryMax);
    Assert.Equal("EUR", found.SalaryCurrency);
    Assert.Equal([trackId], found.TrackIds);
    Assert.Equal("saved description", found.Description);
    Assert.Equal("saved notes", found.Notes);
    Assert.Equal("saved draft", found.CoverLetterDraft);
  }

  [Fact]
  public async Task Autosave_SequentialChanges_AccumulateInStorage()
  {
    var company = await Companies.CreateAsync(new CompanyInput("pixel-forge", "Pixel Forge", null, null, [], [], []));
    var cut = await RenderVacancyPageAsync();
    var id = RenderedVacancyId;

    await SelectCompanyAsync(cut, ToItem(company));
    await WaitForVacancyAsync(id, v => v.CompanyId == company.Id);
    await SelectRoleAsync(cut, SeedData.UnityDeveloperRoleId);
    await WaitForVacancyAsync(id, v => v.RoleId == SeedData.UnityDeveloperRoleId);
    await cut.InvokeAsync(() => SalaryMinField(cut).Instance.ValueChanged.InvokeAsync(4000L));

    var found = await WaitForVacancyAsync(id, v => v.SalaryMin == 4000);
    Assert.Equal(company.Id, found.CompanyId);
    Assert.Equal(SeedData.UnityDeveloperRoleId, found.RoleId);
    Assert.Equal(4000, found.SalaryMin);
  }

  [Fact]
  public async Task Autosave_OtherFieldChangedWithUnsavedDescriptionAndNotes_DoesNotPersistThem()
  {
    var created = await Vacancies.CreateAsync(
      Input("https://example.com/jobs/1") with { Description = "saved description", Notes = "saved notes" });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-description textarea").Input("unsaved description");
    cut.Find(".vacancy-notes textarea").Input("unsaved notes");
    cut.WaitForElement(".vacancy-description .commit-field-toolbar");

    await SelectRoleAsync(cut, SeedData.UnityDeveloperRoleId);

    var found = await WaitForVacancyAsync(created.Id, v => v.RoleId == SeedData.UnityDeveloperRoleId);
    Assert.Equal("saved description", found.Description);
    Assert.Equal("saved notes", found.Notes);
  }

  [Fact]
  public async Task Autosave_OtherFieldChangedWithUnsavedDescription_KeepsDescriptionStoredAsNullWhenNeverSaved()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-description textarea").Input("unsaved description");

    await SelectRoleAsync(cut, SeedData.UnityDeveloperRoleId);

    var found = await WaitForVacancyAsync(created.Id, v => v.RoleId == SeedData.UnityDeveloperRoleId);
    Assert.Null(found.Description);
  }

  [Fact]
  public async Task SaveDescription_Edited_PersistsRawMarkdownOnly()
  {
    var created = await Vacancies.CreateAsync(
      Input("https://example.com/jobs/1", title: "Keep title") with { Description = "old", Notes = "saved notes" });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-description textarea").Input("## New\n\n- item");
    cut.WaitForElement(".vacancy-description .commit-field-toolbar");

    cut.Find(".vacancy-description .commit-field-save").Click();

    var found = await WaitForVacancyAsync(created.Id, v => v.Description == "## New\n\n- item");
    Assert.Equal("## New\n\n- item", found.Description);
    Assert.Equal("Keep title", found.Title);
    Assert.Equal("saved notes", found.Notes);
    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".vacancy-description .commit-field-toolbar")));
  }

  [Fact]
  public async Task SaveNotes_Edited_PersistsNotesOnly()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { Description = "saved description", Notes = "old" });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-notes textarea").Input("new notes");
    cut.WaitForElement(".vacancy-notes .commit-field-toolbar");

    cut.Find(".vacancy-notes .commit-field-save").Click();

    var found = await WaitForVacancyAsync(created.Id, v => v.Notes == "new notes");
    Assert.Equal("new notes", found.Notes);
    Assert.Equal("saved description", found.Description);
  }

  [Fact]
  public async Task SaveDescription_Cleared_StoresEmptyDescription()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { Description = "old" });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-description textarea").Input("");
    cut.WaitForElement(".vacancy-description .commit-field-toolbar");

    cut.Find(".vacancy-description .commit-field-save").Click();

    var found = await WaitForVacancyAsync(created.Id, v => string.IsNullOrEmpty(v.Description));
    Assert.True(string.IsNullOrEmpty(found.Description));
  }

  [Fact]
  public async Task CancelDescription_Edited_RevertsEditorAndStoresNothing()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { Description = "old" });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-description textarea").Input("discarded");
    cut.WaitForElement(".vacancy-description .commit-field-toolbar");

    cut.Find(".vacancy-description .commit-field-cancel").Click();

    cut.WaitForAssertion(() =>
    {
      Assert.Empty(cut.FindAll(".vacancy-description .commit-field-toolbar"));
      Assert.Contains("old", cut.Find(".vacancy-description textarea").TextContent);
      Assert.DoesNotContain("discarded", cut.Find(".vacancy-description textarea").TextContent);
    });
    await Task.Delay(200);
    Assert.Equal("old", (await Vacancies.FindAsync(created.Id))!.Description);
  }

  [Fact]
  public async Task CancelNotes_Edited_RevertsEditorAndStoresNothing()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { Notes = "old" });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-notes textarea").Input("discarded");
    cut.WaitForElement(".vacancy-notes .commit-field-toolbar");

    cut.Find(".vacancy-notes .commit-field-cancel").Click();

    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".vacancy-notes .commit-field-toolbar")));
    await Task.Delay(200);
    Assert.Equal("old", (await Vacancies.FindAsync(created.Id))!.Notes);
  }

  [Fact]
  public async Task Autosave_AfterSuccess_ShowsSavedIndicatorInHeaderWithoutSnackbar()
  {
    var cut = await RenderVacancyPageAsync();
    Assert.Empty(cut.FindAll(".vacancy-saved"));

    await SelectRoleAsync(cut, SeedData.UnityDeveloperRoleId);

    cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".vacancy-header .vacancy-saved")));
    Assert.Empty(Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars);
  }

  [Fact]
  public async Task SaveDescription_Succeeds_ShowsSavedIndicator()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { Description = "old" });
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));
    cut.WaitForElement(".vacancy-description textarea").Input("new");
    cut.WaitForElement(".vacancy-description .commit-field-toolbar");

    cut.Find(".vacancy-description .commit-field-save").Click();

    cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".vacancy-saved")));
  }

  [Fact]
  public async Task Autosave_Rejected_DoesNotShowSavedIndicator()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, created.Id));

    cut.WaitForElement(".vacancy-url input").Input("not a url");

    cut.WaitForElement(".vacancy-url .mud-input-error");
    Assert.Empty(cut.FindAll(".vacancy-saved"));
  }

  private static IRenderedComponent<MudCheckBox<bool>> FormatBox(IRenderedComponent<VacancyPage> cut, string cssClass)
  {
    return cut.FindComponents<MudCheckBox<bool>>().Single(c => c.Instance.Class?.Contains(cssClass) == true);
  }

  private static IRenderedComponent<MudSelect<Guid>> TracksSelect(IRenderedComponent<VacancyPage> cut)
  {
    return cut.FindComponents<MudSelect<Guid>>().Single(c => c.Instance.Class?.Contains("vacancy-tracks") == true);
  }

  private static IRenderedComponent<MudNumericField<long?>> SalaryMaxField(IRenderedComponent<VacancyPage> cut)
  {
    return cut.FindComponents<MudNumericField<long?>>().Single(c => c.Instance.Class?.Contains("vacancy-salary-max") == true);
  }
}
