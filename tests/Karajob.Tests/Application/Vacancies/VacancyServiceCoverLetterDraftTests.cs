using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.Vacancies;

public class VacancyServiceCoverLetterDraftTests : VacancyServiceFixture
{
  private const string Draft = "Hello,\n\nDraft letter.\nBest regards";

  [Fact]
  public async Task CreateAsync_WithDraft_PersistsDraft()
  {
    var created = await Service.CreateAsync(Input() with { CoverLetterDraft = Draft });

    Assert.Equal(Draft, created.CoverLetterDraft);
    Assert.Equal(Draft, (await Service.FindAsync(created.Id))!.CoverLetterDraft);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   \n ")]
  public async Task CreateAsync_BlankDraft_StoredAsNull(string? draft)
  {
    var created = await Service.CreateAsync(Input() with { CoverLetterDraft = draft });

    Assert.Null((await LoadAsync(created.Id)).CoverLetterDraft);
  }

  [Fact]
  public async Task UpdateAsync_WithDraft_ReplacesDraft()
  {
    var created = await Service.CreateAsync(Input() with { CoverLetterDraft = "old" });

    var updated = await Service.UpdateAsync(created.Id, Input() with { CoverLetterDraft = Draft });

    Assert.Equal(Draft, updated.CoverLetterDraft);
    Assert.Equal(Draft, (await LoadAsync(created.Id)).CoverLetterDraft);
  }

  [Fact]
  public async Task UpdateAsync_BlankDraft_ClearsDraft()
  {
    var created = await Service.CreateAsync(Input() with { CoverLetterDraft = "old" });

    await Service.UpdateAsync(created.Id, Input() with { CoverLetterDraft = "  " });

    Assert.Null((await LoadAsync(created.Id)).CoverLetterDraft);
  }

  [Fact]
  public async Task UpdateAsync_NullDraft_KeepsDraft()
  {
    var created = await Service.CreateAsync(Input() with { CoverLetterDraft = "old" });

    await Service.UpdateAsync(created.Id, Input() with { CoverLetterDraft = null });

    Assert.Equal("old", (await LoadAsync(created.Id)).CoverLetterDraft);
  }

  [Fact]
  public async Task SaveCoverLetterDraftAsync_NoPreviousDraft_SavesWithoutReplacing()
  {
    var id = (await Service.CreateAsync(Input())).Id;

    var result = await Service.SaveCoverLetterDraftAsync(id, Draft);

    Assert.Equal(new CoverLetterDraftResult(id, true, false), result);
    Assert.Equal(Draft, (await LoadAsync(id)).CoverLetterDraft);
  }

  [Fact]
  public async Task SaveCoverLetterDraftAsync_ExistingDraft_ReplacesAndReportsReplaced()
  {
    var id = (await Service.CreateAsync(Input() with { CoverLetterDraft = "old" })).Id;

    var result = await Service.SaveCoverLetterDraftAsync(id, Draft);

    Assert.Equal(new CoverLetterDraftResult(id, true, true), result);
    Assert.Equal(Draft, (await LoadAsync(id)).CoverLetterDraft);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   \n\t")]
  public async Task SaveCoverLetterDraftAsync_BlankText_ClearsExistingDraftAndReportsNotSaved(string? text)
  {
    var id = (await Service.CreateAsync(Input() with { CoverLetterDraft = "old" })).Id;

    var result = await Service.SaveCoverLetterDraftAsync(id, text);

    Assert.False(result.Saved);
    Assert.True(result.ReplacedExisting);
    Assert.Null((await LoadAsync(id)).CoverLetterDraft);
  }

  [Fact]
  public async Task SaveCoverLetterDraftAsync_BlankTextWithoutDraft_ReportsNotSavedNorReplaced()
  {
    var id = (await Service.CreateAsync(Input())).Id;

    var result = await Service.SaveCoverLetterDraftAsync(id, " ");

    Assert.Equal(new CoverLetterDraftResult(id, false, false), result);
  }

  [Fact]
  public async Task SaveCoverLetterDraftAsync_WhitespaceOnlyPreviousDraftInDb_NotReportedAsReplaced()
  {
    var id = (await Service.CreateAsync(Input())).Id;
    await MutateAsync(id, v => v.CoverLetterDraft = "  ");

    var result = await Service.SaveCoverLetterDraftAsync(id, Draft);

    Assert.False(result.ReplacedExisting);
  }

  [Fact]
  public async Task SaveCoverLetterDraftAsync_MultilineText_IsStoredVerbatim()
  {
    var id = (await Service.CreateAsync(Input())).Id;

    await Service.SaveCoverLetterDraftAsync(id, Draft);

    Assert.Equal(Draft, (await Service.FindAsync(id))!.CoverLetterDraft);
  }

  [Theory]
  [InlineData(VacancyStage.Inbox)]
  [InlineData(VacancyStage.Targeted)]
  [InlineData(VacancyStage.Preparing)]
  [InlineData(VacancyStage.Applied)]
  [InlineData(VacancyStage.Interviewing)]
  [InlineData(VacancyStage.Closed)]
  public async Task SaveCoverLetterDraftAsync_AnyStage_SavesDraftAndKeepsStage(VacancyStage stage)
  {
    var trackId = await CreateTrackAsync();
    var id = stage == VacancyStage.Inbox
      ? (await Service.CreateAsync(Input(trackIds: [trackId]))).Id
      : await CreateOnBoardAsync(stage, trackId);

    var result = await Service.SaveCoverLetterDraftAsync(id, Draft);

    Assert.True(result.Saved);
    var stored = await LoadAsync(id);
    Assert.Equal(Draft, stored.CoverLetterDraft);
    Assert.Equal(stage, stored.Stage);
  }

  [Fact]
  public async Task SaveCoverLetterDraftAsync_Dismissed_SavesDraft()
  {
    var id = (await Service.CreateAsync(Input())).Id;
    await Service.DismissAsync(id, new DismissInput(DismissReason.Other, null));

    var result = await Service.SaveCoverLetterDraftAsync(id, Draft);

    Assert.True(result.Saved);
    Assert.Equal(Draft, (await LoadAsync(id)).CoverLetterDraft);
  }

  [Fact]
  public async Task SaveCoverLetterDraftAsync_Always_DoesNotAddTimelineEvent()
  {
    var id = (await Service.CreateAsync(Input())).Id;
    var before = (await LoadAsync(id)).Events.Count;

    await Service.SaveCoverLetterDraftAsync(id, Draft);

    Assert.Equal(before, (await LoadAsync(id)).Events.Count);
  }

  [Fact]
  public async Task SaveCoverLetterDraftAsync_UnknownVacancy_ThrowsKeyNotFound()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.SaveCoverLetterDraftAsync(Guid.NewGuid(), Draft));
  }

  [Fact]
  public async Task SaveCoverLetterDraftAsync_AnotherUsersVacancy_ThrowsKeyNotFoundAndKeepsDraft()
  {
    var other = await PersistenceFixtures.AddUserAsync(Database);
    var foreign = await ServiceFor(other.Id).CreateAsync(Input() with { CoverLetterDraft = "theirs" });

    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.SaveCoverLetterDraftAsync(foreign.Id, Draft));

    await using var context = Database.CreateContext(other.Id);
    Assert.Equal("theirs", (await context.Vacancies.SingleAsync(v => v.Id == foreign.Id)).CoverLetterDraft);
  }

  [Fact]
  public async Task FindAsync_VacancyWithoutDraft_ReturnsNullDraft()
  {
    var id = (await Service.CreateAsync(Input())).Id;

    Assert.Null((await Service.FindAsync(id))!.CoverLetterDraft);
  }

  [Fact]
  public async Task GetApplyOptionsAsync_VacancyWithDraft_ReturnsDraft()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);
    await Service.SaveCoverLetterDraftAsync(id, Draft);

    var options = await Service.GetApplyOptionsAsync(id);

    Assert.Equal(Draft, options.CoverLetterDraft);
  }

  [Fact]
  public async Task GetApplyOptionsAsync_VacancyWithoutDraft_ReturnsNullDraft()
  {
    var trackId = await CreateTrackAsync();
    var id = await CreateOnBoardAsync(VacancyStage.Preparing, trackId);

    var options = await Service.GetApplyOptionsAsync(id);

    Assert.Null(options.CoverLetterDraft);
  }

  [Fact]
  public async Task ApplyAsync_WithSubmittedLetter_StoresLetterOnApplicationAndKeepsDraft()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Targeted, trackId);
    await Service.SaveCoverLetterDraftAsync(id, Draft);

    await Service.ApplyAsync(
      id,
      VacancyStage.Targeted,
      new ApplyInput(trackId, cvVersionId, ApplicationChannel.Website, Now, "Final letter"));

    var stored = await LoadAsync(id);
    Assert.Equal("Final letter", stored.Application!.CoverLetter);
    Assert.Equal(Draft, stored.CoverLetterDraft);
  }

  [Fact]
  public async Task ApplyAsync_WithoutLetter_DoesNotCopyDraftToApplication()
  {
    var trackId = await CreateTrackAsync();
    var cvVersionId = await CreatePrimaryCvVersionAsync(trackId);
    var id = await CreateOnBoardAsync(VacancyStage.Targeted, trackId);
    await Service.SaveCoverLetterDraftAsync(id, Draft);

    await Service.ApplyAsync(
      id,
      VacancyStage.Targeted,
      new ApplyInput(trackId, cvVersionId, ApplicationChannel.Website, Now, null));

    var stored = await LoadAsync(id);
    Assert.Null(stored.Application!.CoverLetter);
    Assert.Equal(Draft, stored.CoverLetterDraft);
  }
}
