using Karajob.Application.Common;
using Karajob.Application.JobBoards;
using Karajob.Application.Vacancies;

namespace Karajob.Tests.Application.Vacancies;

public class VacancyServiceJobBoardTests : VacancyServiceFixture
{
  [Fact]
  public async Task CreateAsync_WithJobBoard_ReturnsBoardIdAndName()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("LinkedIn", "https://linkedin.com", null));

    var details = await Service.CreateAsync(Input(jobBoardId: board.Id));

    Assert.Equal(board.Id, details.JobBoardId);
    Assert.Equal("LinkedIn", details.JobBoardName);
  }

  [Fact]
  public async Task CreateAsync_WithoutJobBoard_HasNullBoardIdAndName()
  {
    var details = await Service.CreateAsync(Input());

    Assert.Null(details.JobBoardId);
    Assert.Null(details.JobBoardName);
  }

  [Fact]
  public async Task CreateAsync_WithJobBoard_PersistsJobBoardId()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("LinkedIn", "https://linkedin.com", null));

    var details = await Service.CreateAsync(Input(jobBoardId: board.Id));

    Assert.Equal(board.Id, (await LoadAsync(details.Id)).JobBoardId);
  }

  [Fact]
  public async Task CreateAsync_UnknownJobBoard_FailsWithJobBoardIdErrorAndDoesNotPersist()
  {
    var ex = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.CreateAsync(Input(jobBoardId: Guid.NewGuid())));

    Assert.Contains(nameof(VacancyInput.JobBoardId), ex.Errors.Keys);
    Assert.Equal(0, await CountVacanciesAsync());
  }

  [Fact]
  public async Task UpdateAsync_SetsJobBoard_ReturnsAndPersistsIt()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("hh", "https://hh.ru", null));
    var created = await Service.CreateAsync(Input());

    var updated = await Service.UpdateAsync(created.Id, Input(jobBoardId: board.Id));

    Assert.Equal(board.Id, updated.JobBoardId);
    Assert.Equal("hh", updated.JobBoardName);
    Assert.Equal(board.Id, (await LoadAsync(created.Id)).JobBoardId);
  }

  [Fact]
  public async Task UpdateAsync_ClearsJobBoard_ReturnsNullBoard()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("hh", "https://hh.ru", null));
    var created = await Service.CreateAsync(Input(jobBoardId: board.Id));

    var updated = await Service.UpdateAsync(created.Id, Input());

    Assert.Null(updated.JobBoardId);
    Assert.Null((await LoadAsync(created.Id)).JobBoardId);
  }

  [Fact]
  public async Task UpdateAsync_UnknownJobBoard_FailsWithJobBoardIdErrorAndKeepsOldValue()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("hh", "https://hh.ru", null));
    var created = await Service.CreateAsync(Input(jobBoardId: board.Id));

    var ex = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateAsync(created.Id, Input(jobBoardId: Guid.NewGuid())));

    Assert.Contains(nameof(VacancyInput.JobBoardId), ex.Errors.Keys);
    Assert.Equal(board.Id, (await LoadAsync(created.Id)).JobBoardId);
  }

  [Fact]
  public async Task FindAsync_VacancyWithJobBoard_RoundTripsBoard()
  {
    var board = await JobBoards.CreateAsync(new JobBoardInput("LinkedIn", "https://linkedin.com", null));
    var created = await Service.CreateAsync(Input(jobBoardId: board.Id));

    var found = await Service.FindAsync(created.Id);

    Assert.NotNull(found);
    Assert.Equal(board.Id, found.JobBoardId);
    Assert.Equal("LinkedIn", found.JobBoardName);
  }
}
