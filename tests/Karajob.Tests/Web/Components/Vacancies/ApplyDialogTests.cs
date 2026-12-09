using Bunit;
using Karajob.Application.Cvs;
using Karajob.Domain.Applications;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Components.Vacancies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Vacancies;

public class ApplyDialogTests : VacancyWebFixture
{
  [Fact]
  public async Task Submit_WithPrimaryCvOfTrack_AppliesWithNewestVersionAndCloses()
  {
    var trackId = await CreateTrackAsync();
    var (documentId, _) = await CreateCvAsync("Primary", "v1.pdf");
    var newestVersionId = await AddVersionAsync(documentId, "v2.pdf");
    await SetPrimaryCvAsync(trackId, documentId);
    var vacancyId = await CreateOnBoardAsync(VacancyStage.Preparing, trackId, "https://example.com/jobs/1");
    var (provider, reference) = await ShowAsync(vacancyId, VacancyStage.Preparing);
    provider.WaitForElement(".apply-submit");

    provider.Find(".apply-submit").Click();

    var result = await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    Assert.False(result!.Canceled);
    var vacancy = await FindWithApplicationAsync(vacancyId);
    Assert.Equal(VacancyStage.Applied, vacancy.Stage);
    Assert.Equal(trackId, vacancy.Application!.TrackId);
    Assert.Equal(newestVersionId, vacancy.Application.CvVersionId);
  }

  [Fact]
  public async Task Submit_WithFutureDate_ShowsErrorAndStaysOpenWithoutApplying()
  {
    var trackId = await CreateTrackAsync();
    var (documentId, _) = await CreateCvAsync();
    await SetPrimaryCvAsync(trackId, documentId);
    var vacancyId = await CreateOnBoardAsync(VacancyStage.Preparing, trackId, "https://example.com/jobs/1");
    var (provider, reference) = await ShowAsync(vacancyId, VacancyStage.Preparing);
    provider.WaitForElement(".apply-date");
    var picker = provider.FindComponents<MudDatePicker>().Single(c => c.Instance.Class!.Contains("apply-date"));
    await provider.InvokeAsync(() => picker.Instance.DateChanged.InvokeAsync(DateTime.UtcNow.Date.AddDays(5)));

    provider.Find(".apply-submit").Click();

    provider.WaitForAssertion(() => Assert.NotEmpty(provider.FindAll(".mud-alert, .mud-input-error")));
    Assert.False(reference.Result!.IsCompleted);
    Assert.Equal(VacancyStage.Preparing, (await FindWithApplicationAsync(vacancyId)).Stage);
  }

  [Fact]
  public async Task Submit_VacancyMovedMeanwhile_ShowsErrorAndStaysOpen()
  {
    var trackId = await CreateTrackAsync();
    var (documentId, _) = await CreateCvAsync();
    await SetPrimaryCvAsync(trackId, documentId);
    var vacancyId = await CreateOnBoardAsync(VacancyStage.Preparing, trackId, "https://example.com/jobs/1");
    var (provider, reference) = await ShowAsync(vacancyId, VacancyStage.Preparing);
    provider.WaitForElement(".apply-submit");
    await Vacancies.MoveAsync(vacancyId, VacancyStage.Preparing, VacancyStage.Targeted);

    provider.Find(".apply-submit").Click();

    provider.WaitForAssertion(() => Assert.NotEmpty(provider.FindAll(".mud-alert")));
    Assert.False(reference.Result!.IsCompleted);
    Assert.Equal(VacancyStage.Targeted, (await FindWithApplicationAsync(vacancyId)).Stage);
  }

  [Fact]
  public async Task Cancel_ClosesDialogAsCanceledAndLeavesStage()
  {
    var trackId = await CreateTrackAsync();
    var vacancyId = await CreateOnBoardAsync(VacancyStage.Preparing, trackId, "https://example.com/jobs/1");
    var (provider, reference) = await ShowAsync(vacancyId, VacancyStage.Preparing);
    provider.WaitForElement(".apply-cancel").Click();

    var result = await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));

    Assert.True(result!.Canceled);
    Assert.Equal(VacancyStage.Preparing, (await FindWithApplicationAsync(vacancyId)).Stage);
  }

  [Fact]
  public async Task Render_WithPreferredTrack_PreselectsItAndAppliesWithIt()
  {
    var alpha = await CreateTrackAsync("Alpha");
    var beta = await CreateTrackAsync("Beta");
    var (documentId, versionId) = await CreateCvAsync();
    await SetPrimaryCvAsync(beta, documentId);
    var vacancy = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", trackIds: [alpha, beta]));
    await Vacancies.MoveToBoardAsync(vacancy.Id, [alpha, beta]);
    await Vacancies.MoveAsync(vacancy.Id, VacancyStage.Targeted, VacancyStage.Preparing);
    var (provider, reference) = await ShowDialogAsync(new DialogParameters<ApplyDialog>
    {
      { d => d.VacancyId, vacancy.Id },
      { d => d.ExpectedStage, VacancyStage.Preparing },
      { d => d.PreferredTrackId, beta },
    });
    provider.WaitForElement(".apply-submit");

    provider.WaitForAssertion(() => Assert.False(provider.Find(".apply-submit").HasAttribute("disabled")));
    provider.Find(".apply-submit").Click();

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    var applied = await FindWithApplicationAsync(vacancy.Id);
    Assert.Equal(beta, applied.Application!.TrackId);
    Assert.Equal(versionId, applied.Application.CvVersionId);
  }

  [Fact]
  public async Task Render_TrackWithoutPrimaryCv_ShowsWarningAndDisablesSubmit()
  {
    var trackId = await CreateTrackAsync();
    await CreateCvAsync("Other", "other.pdf");
    var vacancyId = await CreateOnBoardAsync(VacancyStage.Preparing, trackId, "https://example.com/jobs/1");
    var (provider, _) = await ShowAsync(vacancyId, VacancyStage.Preparing);

    provider.WaitForElement(".apply-submit");

    Assert.NotEmpty(provider.FindAll(".mud-alert"));
    Assert.True(provider.Find(".apply-submit").HasAttribute("disabled"));
  }

  [Fact]
  public async Task ChangeTrack_SelectsNewestVersionOfNewTracksPrimaryCv()
  {
    var alpha = await CreateTrackAsync("Alpha");
    var beta = await CreateTrackAsync("Beta");
    var (alphaDocument, _) = await CreateCvAsync("Alpha CV", "alpha.pdf");
    var (betaDocument, _) = await CreateCvAsync("Beta CV", "beta-1.pdf");
    var betaNewest = await AddVersionAsync(betaDocument, "beta-2.pdf");
    await SetPrimaryCvAsync(alpha, alphaDocument);
    await SetPrimaryCvAsync(beta, betaDocument);
    var vacancy = await Vacancies.CreateAsync(Input("https://example.com/jobs/1", trackIds: [alpha, beta]));
    await Vacancies.MoveToBoardAsync(vacancy.Id, [alpha, beta]);
    await Vacancies.MoveAsync(vacancy.Id, VacancyStage.Targeted, VacancyStage.Preparing);
    var (provider, reference) = await ShowAsync(vacancy.Id, VacancyStage.Preparing);
    provider.WaitForElement(".apply-submit");
    var trackSelect = provider.FindComponents<MudSelect<Guid>>().Single(c => c.Instance.Class!.Contains("apply-track"));

    await provider.InvokeAsync(() => trackSelect.Instance.ValueChanged.InvokeAsync(beta));
    provider.Find(".apply-submit").Click();

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    var applied = await FindWithApplicationAsync(vacancy.Id);
    Assert.Equal(beta, applied.Application!.TrackId);
    Assert.Equal(betaNewest, applied.Application.CvVersionId);
  }

  [Fact]
  public async Task Render_TrackOption_ShowsNameAndSummary()
  {
    var trackId = await CreateDetailedTrackAsync();
    var vacancyId = await CreateOnBoardAsync(VacancyStage.Preparing, trackId, "https://example.com/jobs/1");
    var popover = Context.Render<MudPopoverProvider>();
    var provider = Context.Render<MudDialogProvider>();
    await provider.InvokeAsync(() => Context.Services.GetRequiredService<IDialogService>().ShowAsync<ApplyDialog>(
      "Dialog",
      new DialogParameters<ApplyDialog> { { d => d.VacancyId, vacancyId }, { d => d.ExpectedStage, VacancyStage.Preparing } }));

    var item = await OpenAndFindOptionAsync(provider, popover);

    Assert.Contains("Detailed one", item.TextContent);
    Assert.Contains("EN · Mobile, PC · Hybrid", item.TextContent);
  }

  [Fact]
  public async Task Render_TrackSelected_ClosedFieldShowsNameOnly()
  {
    var trackId = await CreateDetailedTrackAsync();
    var vacancyId = await CreateOnBoardAsync(VacancyStage.Preparing, trackId, "https://example.com/jobs/1");
    var (provider, _) = await ShowAsync(vacancyId, VacancyStage.Preparing);
    provider.WaitForElement(".apply-submit");

    provider.WaitForAssertion(() =>
    {
      var select = provider.FindComponents<MudSelect<Guid>>().Single(c => c.Instance.Class!.Contains("apply-track"));
      var fieldText = select.Find("input").GetAttribute("value");
      Assert.Equal("Detailed one", fieldText);
      Assert.DoesNotContain("EN ·", fieldText);
    });
  }

  [Fact]
  public async Task Render_TrackWithoutPrimaryCv_StillShowsNameAndSummaryInOption()
  {
    var trackId = await CreateDetailedTrackAsync();
    var vacancyId = await CreateOnBoardAsync(VacancyStage.Preparing, trackId, "https://example.com/jobs/1");
    var popover = Context.Render<MudPopoverProvider>();
    var provider = Context.Render<MudDialogProvider>();
    await provider.InvokeAsync(() => Context.Services.GetRequiredService<IDialogService>().ShowAsync<ApplyDialog>(
      "Dialog",
      new DialogParameters<ApplyDialog> { { d => d.VacancyId, vacancyId }, { d => d.ExpectedStage, VacancyStage.Preparing } }));

    var item = await OpenAndFindOptionAsync(provider, popover);

    Assert.True(provider.Find(".apply-submit").HasAttribute("disabled"));
    Assert.Contains("Detailed one", item.TextContent);
    Assert.Contains("EN · Mobile, PC · Hybrid", item.TextContent);
  }

  private async Task<Guid> CreateDetailedTrackAsync()
  {
    return await CreateTrackAsync(
      "Detailed one",
      platformIds: [SeedData.PcPlatformId, SeedData.MobilePlatformId],
      workFormat: WorkFormat.Hybrid,
      languageId: SeedData.EnglishLanguageId);
  }

  private async Task<AngleSharp.Dom.IElement> OpenAndFindOptionAsync(IRenderedComponent<MudDialogProvider> provider, IRenderedComponent<MudPopoverProvider> popover)
  {
    provider.WaitForElement(".apply-submit");
    var select = provider.FindComponents<MudSelect<Guid>>().Single(c => c.Instance.Class!.Contains("apply-track"));
    select.Find(".mud-input-control").MouseDown();
    popover.WaitForAssertion(() => Assert.NotEmpty(popover.FindAll(".mud-list-item")));
    return popover.FindAll(".mud-list-item").Single(i => i.TextContent.Contains("Detailed one"));
  }

  public async Task Render_VacancyWithDraft_PrefillsCoverLetterField()
  {
    var (vacancyId, _) = await CreatePreparingWithDraftAsync("Dear team,\nDraft");
    var (provider, _) = await ShowAsync(vacancyId, VacancyStage.Preparing);

    provider.WaitForAssertion(() =>
      Assert.Equal("Dear team,\nDraft", provider.Find(".apply-cover-letter textarea").TextContent.TrimStart('\n', '\r')));
  }

  [Fact]
  public async Task Render_VacancyWithoutDraft_LeavesCoverLetterFieldEmpty()
  {
    var trackId = await CreateTrackAsync();
    var vacancyId = await CreateOnBoardAsync(VacancyStage.Preparing, trackId, "https://example.com/jobs/1");
    var (provider, _) = await ShowAsync(vacancyId, VacancyStage.Preparing);

    provider.WaitForElement(".apply-cover-letter textarea");

    Assert.Equal(string.Empty, provider.Find(".apply-cover-letter textarea").TextContent.Trim());
  }

  [Fact]
  public async Task Submit_PrefilledDraftUntouched_StoresDraftAsApplicationLetter()
  {
    var (vacancyId, _) = await CreatePreparingWithDraftAsync("Draft letter");
    var (provider, reference) = await ShowAsync(vacancyId, VacancyStage.Preparing);
    provider.WaitForAssertion(() => Assert.Contains("Draft letter", provider.Find(".apply-cover-letter textarea").TextContent));
    provider.WaitForAssertion(() => Assert.False(provider.Find(".apply-submit").HasAttribute("disabled")));

    provider.Find(".apply-submit").Click();

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    var applied = await FindWithApplicationAsync(vacancyId);
    Assert.Equal("Draft letter", applied.Application!.CoverLetter);
  }

  [Fact]
  public async Task Submit_PrefilledDraftEdited_StoresEditedLetterAndKeepsDraft()
  {
    var (vacancyId, _) = await CreatePreparingWithDraftAsync("Draft letter");
    var (provider, reference) = await ShowAsync(vacancyId, VacancyStage.Preparing);
    provider.WaitForAssertion(() => Assert.Contains("Draft letter", provider.Find(".apply-cover-letter textarea").TextContent));
    provider.WaitForAssertion(() => Assert.False(provider.Find(".apply-submit").HasAttribute("disabled")));
    provider.Find(".apply-cover-letter textarea").Input("Final letter");

    provider.Find(".apply-submit").Click();

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    var applied = await FindWithApplicationAsync(vacancyId);
    Assert.Equal("Final letter", applied.Application!.CoverLetter);
    Assert.Equal("Draft letter", applied.CoverLetterDraft);
  }

  private async Task<(Guid VacancyId, Guid TrackId)> CreatePreparingWithDraftAsync(string draft)
  {
    var trackId = await CreateTrackAsync();
    var (documentId, _) = await CreateCvAsync();
    await SetPrimaryCvAsync(trackId, documentId);
    var vacancyId = await CreateOnBoardAsync(VacancyStage.Preparing, trackId, "https://example.com/jobs/1");
    await Vacancies.SaveCoverLetterDraftAsync(vacancyId, draft);
    return (vacancyId, trackId);
  }

  private async Task<Guid> AddVersionAsync(Guid documentId, string fileName)
  {
    await Task.Delay(20);
    var content = new byte[] { 0x25, 0x50, 0x44, 0x46, 4, 5, 6 };
    var details = await Cvs.AddVersionAsync(documentId, new CvUpload(fileName, content.Length, () => new MemoryStream(content), null));
    return details.Versions.Single(v => v.FileName == fileName).Id;
  }

  private async Task<Vacancy> FindWithApplicationAsync(Guid vacancyId)
  {
    await using var context = Database.CreateContext(SeedData.OwnerId);
    return await context.Vacancies.Include(v => v.Application).SingleAsync(v => v.Id == vacancyId);
  }

  private Task<(IRenderedComponent<MudDialogProvider> Provider, IDialogReference Reference)> ShowAsync(Guid vacancyId, VacancyStage expectedStage)
  {
    return ShowDialogAsync(new DialogParameters<ApplyDialog>
    {
      { d => d.VacancyId, vacancyId },
      { d => d.ExpectedStage, expectedStage },
    });
  }
}
