using Bunit;
using Karajob.Domain.Vacancies;
using Karajob.Web.Components.Vacancies;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Vacancies;

public partial class VacancyPageTests
{
  [Fact]
  public async Task Render_NoDraftAndNoApplication_CoverLetterButtonHasNoLetterMark()
  {
    var cut = await RenderVacancyPageAsync();

    Assert.DoesNotContain("has-letter", cut.Find(".vacancy-cover-letter-button").ClassList);
  }

  [Fact]
  public async Task Render_VacancyWithDraft_CoverLetterButtonHasLetterMark()
  {
    var cut = await RenderVacancyPageAsync(Input("https://example.com/jobs/1") with { CoverLetterDraft = "Dear team" });

    Assert.Contains("has-letter", cut.Find(".vacancy-cover-letter-button").ClassList);
  }

  [Fact]
  public async Task Render_AppliedVacancyWithSentLetter_CoverLetterButtonHasLetterMark()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Applied, trackId, "https://example.com/jobs/letter", coverLetter: "Hello,\nI am a Unity developer.");

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));

    cut.WaitForAssertion(() => Assert.Contains("has-letter", cut.Find(".vacancy-cover-letter-button").ClassList));
  }

  [Fact]
  public async Task Render_AppliedVacancyWithoutLetterAndDraft_CoverLetterButtonHasNoLetterMark()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Applied, trackId, "https://example.com/jobs/letter");

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));

    cut.WaitForElement(".vacancy-cover-letter-button");
    Assert.DoesNotContain("has-letter", cut.Find(".vacancy-cover-letter-button").ClassList);
  }

  [Theory]
  [InlineData(VacancyStage.Inbox)]
  [InlineData(VacancyStage.Targeted)]
  [InlineData(VacancyStage.Preparing)]
  [InlineData(VacancyStage.Applied)]
  [InlineData(VacancyStage.Closed)]
  public async Task Render_AnyStage_ShowsCoverLetterButton(VacancyStage stage)
  {
    var id = await CreateWithLetterAsync(stage, null);

    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));

    cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".vacancy-cover-letter-button")));
  }

  [Fact]
  public async Task Click_CoverLetterButtonBeforeApply_OpensDialogWithDraftEditor()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { CoverLetterDraft = "Dear team,\nDraft" });
    var (cut, provider) = RenderWithDialogs(created.Id);

    cut.WaitForElement(".vacancy-cover-letter-button").Click();

    provider.WaitForAssertion(() =>
    {
      Assert.Contains("Dear team,\nDraft", provider.Find(".markdown-field textarea").TextContent);
      Assert.Empty(provider.FindAll(".cover-letter-text"));
    });
  }

  [Fact]
  public async Task Click_CoverLetterButtonAfterApply_OpensDialogWithSentLetterReadOnly()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Applied, trackId, "https://example.com/jobs/letter", coverLetter: "Hello,\nI am a Unity developer.");
    var (cut, provider) = RenderWithDialogs(id);

    cut.WaitForElement(".vacancy-cover-letter-button").Click();

    provider.WaitForAssertion(() =>
    {
      Assert.Contains("I am a Unity developer.", provider.Find(".cover-letter-text").TextContent);
      Assert.NotEmpty(provider.FindAll(".cover-letter-copy"));
      Assert.Empty(provider.FindAll("textarea"));
    });
  }

  [Fact]
  public async Task Save_DraftInDialog_PersistsDraftClosesDialogAndMarksButton()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    var (cut, provider) = RenderWithDialogs(created.Id);
    cut.WaitForElement(".vacancy-cover-letter-button").Click();
    provider.WaitForElement(".markdown-field textarea").Input("New draft\nsecond line");
    provider.WaitForElement(".commit-field-toolbar");

    provider.Find(".commit-field-save").Click();

    var found = await WaitForVacancyAsync(created.Id, v => v.CoverLetterDraft == "New draft\nsecond line");
    Assert.Equal("New draft\nsecond line", found.CoverLetterDraft);
    provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".markdown-field")));
    cut.WaitForAssertion(() => Assert.Contains("has-letter", cut.Find(".vacancy-cover-letter-button").ClassList));
  }

  [Fact]
  public async Task Save_DraftInDialog_DoesNotPersistUnsavedDescription()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { Description = "saved description" });
    var (cut, provider) = RenderWithDialogs(created.Id);
    cut.WaitForElement(".vacancy-description textarea").Input("unsaved description");
    cut.Find(".vacancy-cover-letter-button").Click();
    provider.WaitForElement(".markdown-field textarea").Input("A draft");
    provider.WaitForElement(".commit-field-toolbar");

    provider.Find(".commit-field-save").Click();

    var found = await WaitForVacancyAsync(created.Id, v => v.CoverLetterDraft == "A draft");
    Assert.Equal("saved description", found.Description);
  }

  [Fact]
  public async Task Cancel_DraftInDialog_ClosesDialogAndStoresNothing()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { CoverLetterDraft = "old" });
    var (cut, provider) = RenderWithDialogs(created.Id);
    cut.WaitForElement(".vacancy-cover-letter-button").Click();
    provider.WaitForElement(".markdown-field textarea").Input("discarded");
    provider.WaitForElement(".commit-field-toolbar");

    provider.Find(".commit-field-cancel").Click();

    provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".markdown-field")));
    await Task.Delay(200);
    Assert.Equal("old", (await Vacancies.FindAsync(created.Id))!.CoverLetterDraft);
    Assert.Contains("has-letter", cut.Find(".vacancy-cover-letter-button").ClassList);
  }

  [Fact]
  public async Task Save_EmptiedDraftInDialog_StoresNullAndClearsButtonMark()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1") with { CoverLetterDraft = "old" });
    var (cut, provider) = RenderWithDialogs(created.Id);
    cut.WaitForElement(".vacancy-cover-letter-button").Click();
    provider.WaitForElement(".markdown-field textarea").Input("");
    provider.WaitForElement(".commit-field-toolbar");

    provider.Find(".commit-field-save").Click();

    var found = await WaitForVacancyAsync(created.Id, v => v.CoverLetterDraft is null);
    Assert.Null(found.CoverLetterDraft);
    cut.WaitForAssertion(() => Assert.DoesNotContain("has-letter", cut.Find(".vacancy-cover-letter-button").ClassList));
  }

  [Fact]
  public async Task Click_CoverLetterButtonAgainAfterSave_ShowsSavedDraft()
  {
    var created = await Vacancies.CreateAsync(Input("https://example.com/jobs/1"));
    var (cut, provider) = RenderWithDialogs(created.Id);
    cut.WaitForElement(".vacancy-cover-letter-button").Click();
    provider.WaitForElement(".markdown-field textarea").Input("Saved once");
    provider.WaitForElement(".commit-field-toolbar");
    provider.Find(".commit-field-save").Click();
    provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".markdown-field")));

    cut.Find(".vacancy-cover-letter-button").Click();

    provider.WaitForAssertion(() => Assert.Contains("Saved once", provider.Find(".markdown-field textarea").TextContent));
  }

  private (IRenderedComponent<VacancyPage> Cut, IRenderedComponent<MudDialogProvider> Provider) RenderWithDialogs(Guid id)
  {
    Context.Render<MudPopoverProvider>();
    var provider = Context.Render<MudDialogProvider>();
    var cut = Context.Render<VacancyPage>(p => p.Add(c => c.Id, id));
    return (cut, provider);
  }
}
