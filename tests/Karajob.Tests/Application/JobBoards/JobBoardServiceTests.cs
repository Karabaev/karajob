using Karajob.Application.Common;
using Karajob.Application.JobBoards;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.JobBoards;

public class JobBoardServiceTests : JobBoardServiceFixture
{
  [Fact]
  public async Task CreateAsync_ValidInput_ReturnsNormalizedItem()
  {
    var item = await Service.CreateAsync(Input("  Head Hunter ", "HTTPS://HH.RU/", "  Russian board "));

    Assert.NotEqual(Guid.Empty, item.Id);
    Assert.Equal("Head Hunter", item.Name);
    Assert.StartsWith("https://hh.ru", item.Url, StringComparison.Ordinal);
    Assert.Equal("Russian board", item.Description);
    Assert.Equal("https://hh.ru/favicon.ico", item.IconUrl);
  }

  [Fact]
  public async Task CreateAsync_ValidInput_PersistsBoard()
  {
    var item = await Service.CreateAsync(Input());

    await using var context = Database.CreateContext(SeedData.OwnerId);
    var board = await context.JobBoards.SingleAsync(b => b.Id == item.Id);
    Assert.Equal("LinkedIn", board.Name);
    Assert.Equal("linkedin", board.NormalizedName);
  }

  [Fact]
  public async Task CreateAsync_BlankDescription_StoredAsNull()
  {
    var item = await Service.CreateAsync(Input(description: "   "));

    Assert.Null(item.Description);
  }

  [Fact]
  public async Task CreateAsync_UrlWithPath_IconUrlUsesHostFavicon()
  {
    var item = await Service.CreateAsync(Input(url: "https://www.linkedin.com/jobs/search?x=1"));

    Assert.Equal("https://www.linkedin.com/favicon.ico", item.IconUrl);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public async Task CreateAsync_BlankName_ThrowsValidationErrorOnName(string name)
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.CreateAsync(Input(name: name)));

    Assert.Contains(nameof(JobBoardInput.Name), exception.Errors.Keys);
  }

  [Theory]
  [InlineData("")]
  [InlineData("not a url")]
  [InlineData("ftp://example.com")]
  public async Task CreateAsync_InvalidUrl_ThrowsValidationErrorOnUrl(string url)
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.CreateAsync(Input(url: url)));

    Assert.Contains(nameof(JobBoardInput.Url), exception.Errors.Keys);
  }

  [Fact]
  public async Task CreateAsync_BlankNameAndInvalidUrl_ReportsBothFields()
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.CreateAsync(Input(name: " ", url: "x")));

    Assert.Contains(nameof(JobBoardInput.Name), exception.Errors.Keys);
    Assert.Contains(nameof(JobBoardInput.Url), exception.Errors.Keys);
  }

  [Theory]
  [InlineData("LinkedIn")]
  [InlineData("linkedin")]
  [InlineData("  LINKEDIN  ")]
  public async Task CreateAsync_DuplicateNameIgnoringCase_ThrowsValidationErrorOnName(string name)
  {
    await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com"));

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(Input(name, "https://other.example.com")));

    Assert.Contains(nameof(JobBoardInput.Name), exception.Errors.Keys);
  }

  [Fact]
  public async Task CreateAsync_DuplicateUrl_ThrowsValidationErrorOnUrl()
  {
    await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com/jobs"));

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.CreateAsync(Input("Other", "HTTPS://LinkedIn.com/jobs")));

    Assert.Contains(nameof(JobBoardInput.Url), exception.Errors.Keys);
  }

  [Fact]
  public async Task CreateAsync_Rejected_DoesNotPersist()
  {
    await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com"));

    await Assert.ThrowsAsync<ValidationFailedException>(() => Service.CreateAsync(Input("linkedin", "https://x.example.com")));

    await using var context = Database.CreateContext(SeedData.OwnerId);
    Assert.Equal(1, await context.JobBoards.CountAsync());
  }

  [Fact]
  public async Task ListAsync_NoQuery_ReturnsAllSortedByNameIgnoringCase()
  {
    await Service.CreateAsync(Input("hh", "https://hh.ru"));
    await Service.CreateAsync(Input("Indeed", "https://indeed.com"));
    await Service.CreateAsync(Input("Glassdoor", "https://glassdoor.com"));

    var items = await Service.ListAsync(null);

    Assert.Equal(["Glassdoor", "hh", "Indeed"], items.Select(i => i.Name));
  }

  [Fact]
  public async Task ListAsync_Empty_ReturnsEmptyList()
  {
    var items = await Service.ListAsync(null);

    Assert.Empty(items);
  }

  [Fact]
  public async Task ListAsync_QueryMatchesNameIgnoringCase_FiltersByName()
  {
    await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com"));
    await Service.CreateAsync(Input("Indeed", "https://indeed.com"));

    var items = await Service.ListAsync("LINKED");

    Assert.Equal(["LinkedIn"], items.Select(i => i.Name));
  }

  [Fact]
  public async Task ListAsync_QueryMatchesUrl_FiltersByUrl()
  {
    await Service.CreateAsync(Input("Work", "https://hh.ru"));
    await Service.CreateAsync(Input("Other", "https://indeed.com"));

    var items = await Service.ListAsync("hh.ru");

    Assert.Equal(["Work"], items.Select(i => i.Name));
  }

  [Fact]
  public async Task ListAsync_CyrillicQuery_MatchesIgnoringCase()
  {
    await Service.CreateAsync(Input("Хедхантер", "https://hh.ru"));
    await Service.CreateAsync(Input("Indeed", "https://indeed.com"));

    var items = await Service.ListAsync("ХЕДХ");

    Assert.Equal(["Хедхантер"], items.Select(i => i.Name));
  }

  [Fact]
  public async Task ListAsync_WhitespaceQuery_ReturnsAll()
  {
    await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com"));
    await Service.CreateAsync(Input("Indeed", "https://indeed.com"));

    var items = await Service.ListAsync("   ");

    Assert.Equal(2, items.Count);
  }

  [Fact]
  public async Task ListAsync_NoMatch_ReturnsEmpty()
  {
    await Service.CreateAsync(Input());

    var items = await Service.ListAsync("zzz");

    Assert.Empty(items);
  }

  [Fact]
  public async Task ListAsync_OtherUser_SeesSameBoards()
  {
    await Service.CreateAsync(Input());
    var other = await PersistenceFixtures.AddUserAsync(Database);

    var items = await ServiceFor(other.Id).ListAsync(null);

    Assert.Equal(["LinkedIn"], items.Select(i => i.Name));
  }

  [Fact]
  public async Task CreateAsync_NoFlag_DoesNotRequirePaidSubscription()
  {
    var item = await Service.CreateAsync(Input());

    Assert.False(item.RequiresPaidSubscription);
  }

  [Fact]
  public async Task CreateAsync_RequiresPaidSubscription_PersistsFlag()
  {
    var item = await Service.CreateAsync(Input(requiresPaidSubscription: true));

    Assert.True(item.RequiresPaidSubscription);
    await using var context = Database.CreateContext(SeedData.OwnerId);
    Assert.True((await context.JobBoards.SingleAsync(b => b.Id == item.Id)).RequiresPaidSubscription);
  }

  [Fact]
  public async Task UpdateAsync_TogglesPaidSubscriptionFlag()
  {
    var created = await Service.CreateAsync(Input());

    var on = await Service.UpdateAsync(created.Id, Input(requiresPaidSubscription: true));
    var off = await Service.UpdateAsync(created.Id, Input(requiresPaidSubscription: false));

    Assert.True(on.RequiresPaidSubscription);
    Assert.False(off.RequiresPaidSubscription);
  }

  [Fact]
  public async Task ListAsync_ReturnsPaidSubscriptionFlag()
  {
    await Service.CreateAsync(Input("Flexjobs", "https://flexjobs.com", requiresPaidSubscription: true));
    await Service.CreateAsync(Input("Indeed", "https://indeed.com"));

    var items = await Service.ListAsync(null);

    Assert.True(items.Single(i => i.Name == "Flexjobs").RequiresPaidSubscription);
    Assert.False(items.Single(i => i.Name == "Indeed").RequiresPaidSubscription);
  }

  [Fact]
  public async Task ListAsync_BoardWithoutVacancies_CountsZero()
  {
    await Service.CreateAsync(Input());

    var items = await Service.ListAsync(null);

    Assert.Equal(0, Assert.Single(items).VacancyCount);
  }

  [Fact]
  public async Task ListAsync_VacanciesOfBoard_CountsPerBoard()
  {
    var linkedIn = await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com"));
    var indeed = await Service.CreateAsync(Input("Indeed", "https://indeed.com"));
    await PersistenceFixtures.AddVacancyWithJobBoardAsync(Database, SeedData.OwnerId, linkedIn.Id);
    await PersistenceFixtures.AddVacancyWithJobBoardAsync(Database, SeedData.OwnerId, linkedIn.Id);
    await PersistenceFixtures.AddVacancyWithJobBoardAsync(Database, SeedData.OwnerId, indeed.Id);

    var items = await Service.ListAsync(null);

    Assert.Equal(2, items.Single(i => i.Id == linkedIn.Id).VacancyCount);
    Assert.Equal(1, items.Single(i => i.Id == indeed.Id).VacancyCount);
  }

  [Fact]
  public async Task ListAsync_VacancyOfAnotherUser_IsNotCounted()
  {
    var board = await Service.CreateAsync(Input());
    var other = await PersistenceFixtures.AddUserAsync(Database);
    await PersistenceFixtures.AddVacancyWithJobBoardAsync(Database, other.Id, board.Id);

    var items = await Service.ListAsync(null);

    Assert.Equal(0, Assert.Single(items).VacancyCount);
  }

  [Fact]
  public async Task FindAsync_VacanciesOfBoard_ReturnsCount()
  {
    var board = await Service.CreateAsync(Input());
    await PersistenceFixtures.AddVacancyWithJobBoardAsync(Database, SeedData.OwnerId, board.Id);

    var found = await Service.FindAsync(board.Id);

    Assert.Equal(1, found!.VacancyCount);
  }

  [Fact]
  public async Task UpdateAsync_VacanciesOfBoard_ReturnsCount()
  {
    var board = await Service.CreateAsync(Input());
    await PersistenceFixtures.AddVacancyWithJobBoardAsync(Database, SeedData.OwnerId, board.Id);

    var updated = await Service.UpdateAsync(board.Id, Input(description: "new"));

    Assert.Equal(1, updated.VacancyCount);
  }

  [Fact]
  public async Task FindAsync_Existing_ReturnsItem()
  {
    var created = await Service.CreateAsync(Input(description: "d"));

    var found = await Service.FindAsync(created.Id);

    Assert.NotNull(found);
    Assert.Equal(created.Id, found.Id);
    Assert.Equal("LinkedIn", found.Name);
    Assert.Equal("d", found.Description);
  }

  [Fact]
  public async Task FindAsync_Unknown_ReturnsNull()
  {
    var found = await Service.FindAsync(Guid.NewGuid());

    Assert.Null(found);
  }

  [Fact]
  public async Task UpdateAsync_ValidInput_ChangesAllFields()
  {
    var created = await Service.CreateAsync(Input());

    var updated = await Service.UpdateAsync(created.Id, Input("Head Hunter", "https://hh.ru", "RU"));

    Assert.Equal(created.Id, updated.Id);
    Assert.Equal("Head Hunter", updated.Name);
    Assert.StartsWith("https://hh.ru", updated.Url, StringComparison.Ordinal);
    Assert.Equal("RU", updated.Description);
    Assert.Equal("https://hh.ru/favicon.ico", updated.IconUrl);
    await using var context = Database.CreateContext(SeedData.OwnerId);
    var board = await context.JobBoards.SingleAsync();
    Assert.Equal("head hunter", board.NormalizedName);
  }

  [Fact]
  public async Task UpdateAsync_SameNameDifferentCase_Succeeds()
  {
    var created = await Service.CreateAsync(Input("LinkedIn"));

    var updated = await Service.UpdateAsync(created.Id, Input("LINKEDIN"));

    Assert.Equal("LINKEDIN", updated.Name);
  }

  [Fact]
  public async Task UpdateAsync_UnchangedUrl_Succeeds()
  {
    var created = await Service.CreateAsync(Input());

    var updated = await Service.UpdateAsync(created.Id, Input(description: "new"));

    Assert.Equal("new", updated.Description);
  }

  [Fact]
  public async Task UpdateAsync_NameTakenByAnotherBoard_ThrowsValidationErrorOnName()
  {
    await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com"));
    var second = await Service.CreateAsync(Input("Indeed", "https://indeed.com"));

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateAsync(second.Id, Input("linkedin", "https://indeed.com")));

    Assert.Contains(nameof(JobBoardInput.Name), exception.Errors.Keys);
  }

  [Fact]
  public async Task UpdateAsync_UrlTakenByAnotherBoard_ThrowsValidationErrorOnUrl()
  {
    await Service.CreateAsync(Input("LinkedIn", "https://linkedin.com"));
    var second = await Service.CreateAsync(Input("Indeed", "https://indeed.com"));

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateAsync(second.Id, Input("Indeed", "https://linkedin.com")));

    Assert.Contains(nameof(JobBoardInput.Url), exception.Errors.Keys);
  }

  [Fact]
  public async Task UpdateAsync_BlankName_ThrowsValidationErrorOnName()
  {
    var created = await Service.CreateAsync(Input());

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.UpdateAsync(created.Id, Input(name: " ")));

    Assert.Contains(nameof(JobBoardInput.Name), exception.Errors.Keys);
  }

  [Fact]
  public async Task UpdateAsync_Unknown_ThrowsKeyNotFound()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.UpdateAsync(Guid.NewGuid(), Input()));
  }

  [Fact]
  public async Task DeleteAsync_Unused_RemovesBoard()
  {
    var created = await Service.CreateAsync(Input());

    await Service.DeleteAsync(created.Id);

    await using var context = Database.CreateContext(SeedData.OwnerId);
    Assert.False(await context.JobBoards.AnyAsync());
  }

  [Fact]
  public async Task DeleteAsync_Unknown_ThrowsKeyNotFound()
  {
    await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.DeleteAsync(Guid.NewGuid()));
  }

  [Fact]
  public async Task DeleteAsync_ReferencedByVacancyOfCurrentUser_ThrowsWholeEntityErrorAndKeepsBoard()
  {
    var created = await Service.CreateAsync(Input());
    await PersistenceFixtures.AddVacancyWithJobBoardAsync(Database, SeedData.OwnerId, created.Id);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.DeleteAsync(created.Id));

    Assert.Contains(string.Empty, exception.Errors.Keys);
    await using var context = Database.CreateContext(SeedData.OwnerId);
    Assert.True(await context.JobBoards.AnyAsync(b => b.Id == created.Id));
  }

  [Fact]
  public async Task DeleteAsync_ReferencedByVacancyOfAnotherUser_ThrowsWholeEntityError()
  {
    var created = await Service.CreateAsync(Input());
    var other = await PersistenceFixtures.AddUserAsync(Database);
    await PersistenceFixtures.AddVacancyWithJobBoardAsync(Database, other.Id, created.Id);

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.DeleteAsync(created.Id));

    Assert.Contains(string.Empty, exception.Errors.Keys);
  }
}
