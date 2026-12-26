using Karajob.Application.Common;
using Karajob.Web.Components.Shared;

namespace Karajob.Tests.Web.Components.Shared;

public class FieldAutosaveTests
{
  private record Details(string Name, string Note);

  private record Input(string Name, string Note);

  private readonly List<Input> _updates = [];
  private Details? _stored = new("name", "note");
  private Func<Input, Task<Details>> _update;

  [Fact]
  public async Task SaveAsync_Success_ReplacesDetailsAndShowsSaved()
  {
    var autosave = Create();

    var saved = await autosave.SaveAsync(i => i with { Name = "New" }, "Name");

    Assert.True(saved);
    Assert.Equal(new Details("New", "note"), autosave.Details);
    Assert.True(autosave.ShowSaved);
    Assert.Empty(autosave.Errors);
  }

  [Fact]
  public async Task SaveAsync_WhileAnotherSaveIsRunning_RunsAfterItOnItsResult()
  {
    var gate = new TaskCompletionSource();
    _update = async input =>
    {
      if (_updates.Count == 1)
      {
        await gate.Task;
      }

      return new Details(input.Name.ToUpperInvariant(), input.Note);
    };
    var autosave = Create();

    var first = autosave.SaveAsync(i => i with { Name = "first" }, "Name");
    var second = autosave.SaveAsync(i => i with { Note = "second" }, "Note");

    Assert.Single(_updates);
    gate.SetResult();
    await Task.WhenAll(first, second);
    Assert.Equal([new Input("first", "note"), new Input("FIRST", "second")], _updates);
    Assert.Equal(new Details("FIRST", "second"), autosave.Details);
  }

  [Fact]
  public async Task SaveAsync_AfterFailedSave_DoesNotCarryTheFailedEdit()
  {
    var autosave = Create();
    Fail("Name");
    await autosave.SaveAsync(i => i with { Name = "" }, "Name");
    Succeed();

    await autosave.SaveAsync(i => i with { Note = "other" }, "Note");

    Assert.Equal(new Input("name", "other"), _updates[^1]);
  }

  [Fact]
  public async Task SaveAsync_ValidationFails_KeepsDetailsAndReportsFieldErrors()
  {
    var autosave = Create();
    Fail("Name");

    var saved = await autosave.SaveAsync(i => i with { Name = "" }, "Name");

    Assert.False(saved);
    Assert.Equal(new Details("name", "note"), autosave.Details);
    Assert.Equal("Name is wrong", autosave.Errors["Name"]);
    Assert.False(autosave.ShowSaved);
  }

  [Fact]
  public async Task SaveAsync_ValidationFailsAgain_ReplacesErrorsOfItsFieldsOnly()
  {
    var autosave = Create();
    Fail("Name", "Slug");
    await autosave.SaveAsync(i => i, "Name", "Slug");
    Fail("Note");
    await autosave.SaveAsync(i => i, "Note");
    Fail("Name");

    await autosave.SaveAsync(i => i, "Name", "Slug");

    Assert.Equal(["Name", "Note"], autosave.Errors.Keys.Order());
  }

  [Fact]
  public async Task SaveAsync_Success_RemovesErrorsOfItsFieldsAndTheGeneralOne()
  {
    var autosave = Create();
    Fail("Name", "");
    await autosave.SaveAsync(i => i, "Name");
    Succeed();

    await autosave.SaveAsync(i => i, "Name");

    Assert.Empty(autosave.Errors);
    Assert.True(autosave.ShowSaved);
  }

  [Fact]
  public async Task SaveAsync_SuccessWhileAnotherFieldHasAnError_DoesNotShowSaved()
  {
    var autosave = Create();
    Fail("Name");
    await autosave.SaveAsync(i => i with { Name = "" }, "Name");
    Succeed();

    var saved = await autosave.SaveAsync(i => i with { Note = "other" }, "Note");

    Assert.True(saved);
    Assert.Equal(["Name"], autosave.Errors.Keys);
    Assert.False(autosave.ShowSaved);
  }

  [Fact]
  public async Task SaveAsync_EntityNotFound_SetsNotFound()
  {
    var autosave = Create();
    _update = _ => throw new KeyNotFoundException();

    var saved = await autosave.SaveAsync(i => i, "Name");

    Assert.False(saved);
    Assert.True(autosave.NotFound);
  }

  [Fact]
  public async Task SaveAsync_UnexpectedException_PropagatesAndDoesNotBlockLaterSaves()
  {
    var autosave = Create();
    _update = _ => Task.FromException<Details>(new InvalidOperationException("boom"));

    await Assert.ThrowsAsync<InvalidOperationException>(() => autosave.SaveAsync(i => i with { Name = "lost" }, "Name"));
    Succeed();
    var saved = await autosave.SaveAsync(i => i with { Note = "later" }, "Note").WaitAsync(TimeSpan.FromSeconds(3));

    Assert.True(saved);
    Assert.Equal(new Details("name", "later"), autosave.Details);
  }

  [Fact]
  public async Task RunAsync_SlowChangeReturningOlderDetails_DoesNotUndoAnEditMadeMeanwhile()
  {
    var gate = new TaskCompletionSource();
    var autosave = Create();

    var change = autosave.RunAsync(async () =>
    {
      var older = _stored!;
      await gate.Task;
      return _stored = older with { Note = "changed" };
    });
    var edit = autosave.SaveAsync(i => i with { Name = "edited" }, "Name");
    gate.SetResult();
    await Task.WhenAll(change, edit);

    Assert.Equal(new Input("edited", "changed"), Assert.Single(_updates));
    Assert.Equal(new Details("edited", "changed"), autosave.Details);
    Assert.True(autosave.ShowSaved);
  }

  [Fact]
  public async Task RunAsync_KeyNotFound_SetsNotFound()
  {
    var autosave = Create();

    var saved = await autosave.RunAsync(() => Task.FromException<Details>(new KeyNotFoundException()));

    Assert.False(saved);
    Assert.True(autosave.NotFound);
  }

  [Fact]
  public async Task SaveAsync_StoredValuesChangedElsewhere_KeepsThem()
  {
    var autosave = Create();
    _stored = new Details("name", "changed elsewhere");

    await autosave.SaveAsync(i => i with { Name = "New" }, "Name");

    Assert.Equal(new Input("New", "changed elsewhere"), Assert.Single(_updates));
  }

  [Fact]
  public async Task SaveAsync_RecordDeletedElsewhere_SetsNotFoundWithoutUpdating()
  {
    var autosave = Create();
    _stored = null;

    Assert.False(await autosave.SaveAsync(i => i, "Name"));

    Assert.True(autosave.NotFound);
    Assert.Empty(_updates);
  }

  [Fact]
  public async Task SaveAsync_ValidationFailsBesideAnOlderError_ReportsItsOwnAsLast()
  {
    var autosave = Create();
    Fail("Name");
    await autosave.SaveAsync(i => i, "Name");
    Fail("Note");

    await autosave.SaveAsync(i => i, "Note");

    Assert.Equal("Note is wrong", autosave.LastError);
  }

  [Fact]
  public async Task DeleteAsync_WhileASaveIsRunning_WaitsForIt()
  {
    var gate = new TaskCompletionSource();
    _update = async input =>
    {
      await gate.Task;
      return new Details(input.Name, input.Note);
    };
    var autosave = Create();
    var deleted = false;

    var save = autosave.SaveAsync(i => i with { Name = "New" }, "Name");
    var delete = autosave.DeleteAsync(() =>
    {
      deleted = true;
      return Task.CompletedTask;
    });

    Assert.False(deleted);
    gate.SetResult();
    await Task.WhenAll(save, delete);
    Assert.True(deleted);
  }

  [Fact]
  public async Task ClearErrors_RemovesOnlyTheGivenFields()
  {
    var autosave = Create();
    Fail("Name", "Note");
    await autosave.SaveAsync(i => i, "Name", "Note");

    autosave.ClearErrors("Name");

    Assert.Equal(["Note"], autosave.Errors.Keys);
  }

  private FieldAutosave<Details, Input> Create()
  {
    return new FieldAutosave<Details, Input>(
      new Details("name", "note"),
      () => Task.FromResult(_stored),
      details => new Input(details.Name, details.Note),
      async input =>
      {
        _updates.Add(input);
        return _stored = await _update(input);
      });
  }

  private void Succeed()
  {
    _update = input => Task.FromResult(new Details(input.Name, input.Note));
  }

  private void Fail(params string[] fields)
  {
    var errors = fields.ToDictionary(field => field, field => $"{field} is wrong");
    _update = _ => Task.FromException<Details>(new ValidationFailedException(errors));
  }

  public FieldAutosaveTests()
  {
    _update = null!;
    Succeed();
  }
}
