using Karajob.Domain.Cvs;
using Karajob.Infrastructure.Persistence;
using Karajob.Infrastructure.Persistence.DataPatches;
using Karajob.Tests.Application.Tracks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Karajob.Tests.Infrastructure.Persistence;

public class DataPatchRunnerTests : IAsyncLifetime
{
  private static readonly DateTime Now = new(2026, 12, 7, 9, 30, 0, DateTimeKind.Utc);

  private readonly FixedTimeProvider clock = new(Now);
  private readonly List<int> executed = [];
  private SqliteTestDatabase database = null!;

  public async Task InitializeAsync()
  {
    database = await SqliteTestDatabase.CreateAsync();
  }

  public async Task DisposeAsync()
  {
    await database.DisposeAsync();
  }

  [Fact]
  public async Task RunAsync_PatchesRegisteredOutOfOrder_AppliesThemInNumberOrder()
  {
    var runner = CreateRunner(Patch(3, "Third"), Patch(1, "First"), Patch(2, "Second"));

    await RunAsync(runner);

    Assert.Equal([1, 2, 3], executed);
  }

  [Fact]
  public async Task RunAsync_AppliedPatches_RecordsRowWithNameAndAppliedAt()
  {
    var runner = CreateRunner(Patch(2, "Second"), Patch(1, "First"));

    await RunAsync(runner);

    var rows = await RecordedAsync();
    Assert.Equal([1, 2], rows.Select(r => r.Number));
    Assert.Equal(["First", "Second"], rows.Select(r => r.Name));
    Assert.All(rows, r => Assert.Equal(Now, r.AppliedAt));
  }

  [Fact]
  public async Task RunAsync_CalledTwice_AppliesNothingTheSecondTime()
  {
    var runner = CreateRunner(Patch(1, "First"), Patch(2, "Second"));
    await RunAsync(runner);
    executed.Clear();

    await RunAsync(runner);

    Assert.Empty(executed);
    Assert.Equal(2, (await RecordedAsync()).Count);
  }

  [Fact]
  public async Task RunAsync_PatchAlreadyRecorded_SkipsItAndRunsTheRest()
  {
    await RecordAsync(1, "First");
    var runner = CreateRunner(Patch(1, "First"), Patch(2, "Second"));

    await RunAsync(runner);

    Assert.Equal([2], executed);
    Assert.Equal([1, 2], (await RecordedAsync()).Select(r => r.Number));
  }

  [Fact]
  public async Task RunAsync_NoPatches_RecordsNothing()
  {
    await RunAsync(CreateRunner());

    Assert.Empty(await RecordedAsync());
  }

  [Fact]
  public async Task RunAsync_ThrowingPatch_PropagatesTheException()
  {
    var runner = CreateRunner(Throwing(1));

    var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(runner));

    Assert.Equal("boom", exception.Message);
  }

  [Fact]
  public async Task RunAsync_ThrowingPatchAfterWriting_RollsBackItsDataAndLeavesNoRow()
  {
    var runner = CreateRunner(Throwing(1));

    await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(runner));

    await using var context = database.CreateContext(SeedData.OwnerId);
    Assert.Empty(await RecordedAsync());
    Assert.False(await context.Tags.AnyAsync(t => t.Name == "patched"));
  }

  [Fact]
  public async Task RunAsync_ThrowingPatchAfterWritingCvText_RollsBackTheTextChange()
  {
    var (_, version) = await PersistenceFixtures.AddCvAsync(database, SeedData.OwnerId);
    var runner = CreateRunner(new FakePatch(1, "Sets text and fails", executed, async context =>
    {
      var tracked = await context.CvVersions.SingleAsync(v => v.Id == version.Id);
      tracked.ExtractedText = "changed";
      await context.SaveChangesAsync();
      throw new InvalidOperationException("boom");
    }));

    await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(runner));

    await using var verify = database.CreateContext(SeedData.OwnerId);
    Assert.Null(await verify.CvVersions.Where(v => v.Id == version.Id).Select(v => v.ExtractedText).SingleAsync());
  }

  [Fact]
  public async Task RunAsync_SuccessfulPatchWritingData_CommitsItsDataWithTheRow()
  {
    var runner = CreateRunner(new FakePatch(1, "Adds tag", executed, async context =>
    {
      context.Tags.Add(new Tag(SeedData.OwnerId, "patched"));
      await context.SaveChangesAsync();
    }));

    await RunAsync(runner);

    await using var context = database.CreateContext(SeedData.OwnerId);
    Assert.True(await context.Tags.AnyAsync(t => t.Name == "patched"));
    Assert.Single(await RecordedAsync());
  }

  [Fact]
  public async Task RunAsync_LaterPatchThrows_EarlierPatchesStayRecorded()
  {
    var runner = CreateRunner(Patch(1, "First"), Throwing(2));

    await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(runner));

    var rows = await RecordedAsync();
    var row = Assert.Single(rows);
    Assert.Equal(1, row.Number);
  }

  [Fact]
  public async Task RunAsync_DuplicateNumbers_ThrowsInvalidOperationAndAppliesNothing()
  {
    var runner = CreateRunner(Patch(1, "First"), Patch(2, "Second"), Patch(2, "Also second"));

    await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(runner));

    Assert.Empty(executed);
    Assert.Empty(await RecordedAsync());
  }

  private FakePatch Patch(int number, string name)
  {
    return new FakePatch(number, name, executed, _ => Task.CompletedTask);
  }

  private FakePatch Throwing(int number)
  {
    return new FakePatch(number, "Throwing", executed, async context =>
    {
      context.Tags.Add(new Tag(SeedData.OwnerId, "patched"));
      await context.SaveChangesAsync();
      throw new InvalidOperationException("boom");
    });
  }

  private DataPatchRunner CreateRunner(params IDataPatch[] patches)
  {
    return new DataPatchRunner(patches, clock, NullLogger<DataPatchRunner>.Instance);
  }

  private async Task RunAsync(DataPatchRunner runner)
  {
    await using var context = database.CreateContext(SeedData.OwnerId);
    await runner.RunAsync(context);
  }

  private async Task RecordAsync(int number, string name)
  {
    await using var context = database.CreateContext(SeedData.OwnerId);
    context.AppliedDataPatches.Add(new AppliedDataPatch(number, name, Now.AddDays(-1)));
    await context.SaveChangesAsync();
  }

  private async Task<List<AppliedDataPatch>> RecordedAsync()
  {
    await using var context = database.CreateContext(SeedData.OwnerId);
    return await context.AppliedDataPatches.OrderBy(p => p.Number).ToListAsync();
  }

  private class FakePatch(int number, string name, List<int> executed, Func<KarajobDbContext, Task> action) : IDataPatch
  {
    public int Number => number;
    public string Name => name;

    public async Task ApplyAsync(KarajobDbContext context, CancellationToken cancellationToken)
    {
      executed.Add(number);
      await action(context);
    }
  }
}
