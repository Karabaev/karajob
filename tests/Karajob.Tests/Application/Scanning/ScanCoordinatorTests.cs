using Karajob.Application.Scanning;
using Karajob.Domain.Scanning;

namespace Karajob.Tests.Application.Scanning;

public class ScanCoordinatorTests
{
  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

  [Fact]
  public async Task TryRunAsync_NothingRunning_RunsExecutorAndReturnsTrue()
  {
    var executor = new BlockingExecutor();
    var coordinator = new ScanCoordinator(executor);
    executor.Release();

    var ran = await coordinator.TryRunAsync(ScanTrigger.Manual);

    Assert.True(ran);
    Assert.Equal([ScanTrigger.Manual], executor.Triggers);
  }

  [Fact]
  public async Task TryRunAsync_WhileRunning_ReturnsFalseWithoutCallingExecutorAgain()
  {
    var executor = new BlockingExecutor();
    var coordinator = new ScanCoordinator(executor);
    var first = coordinator.TryRunAsync(ScanTrigger.Scheduled);
    await executor.Started.WaitAsync(Timeout);

    var second = await coordinator.TryRunAsync(ScanTrigger.Manual);

    Assert.False(second);
    Assert.Equal([ScanTrigger.Scheduled], executor.Triggers);
    executor.Release();
    await first.WaitAsync(Timeout);
  }

  [Fact]
  public async Task IsRunning_WhileExecutorBlocked_IsTrue()
  {
    var executor = new BlockingExecutor();
    var coordinator = new ScanCoordinator(executor);
    var first = coordinator.TryRunAsync(ScanTrigger.Scheduled);
    await executor.Started.WaitAsync(Timeout);

    Assert.True(coordinator.IsRunning);

    executor.Release();
    await first.WaitAsync(Timeout);
  }

  [Fact]
  public void IsRunning_Initially_IsFalse()
  {
    var coordinator = new ScanCoordinator(new BlockingExecutor());

    Assert.False(coordinator.IsRunning);
  }

  [Fact]
  public async Task TryRunAsync_AfterFirstCompleted_ReturnsTrueAgainAndIsNotRunning()
  {
    var executor = new BlockingExecutor();
    var coordinator = new ScanCoordinator(executor);
    var first = coordinator.TryRunAsync(ScanTrigger.Scheduled);
    await executor.Started.WaitAsync(Timeout);
    executor.Release();
    Assert.True(await first.WaitAsync(Timeout));

    var again = await coordinator.TryRunAsync(ScanTrigger.Manual).WaitAsync(Timeout);

    Assert.True(again);
    Assert.False(coordinator.IsRunning);
    Assert.Equal([ScanTrigger.Scheduled, ScanTrigger.Manual], executor.Triggers);
  }

  [Fact]
  public async Task TryRunAsync_ExecutorThrows_ReleasesTheLock()
  {
    var executor = new BlockingExecutor { FailWith = new InvalidOperationException("boom") };
    var coordinator = new ScanCoordinator(executor);
    executor.Release();

    await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.TryRunAsync(ScanTrigger.Scheduled));

    Assert.False(coordinator.IsRunning);
    executor.FailWith = null;
    Assert.True(await coordinator.TryRunAsync(ScanTrigger.Manual).WaitAsync(Timeout));
  }

  private class BlockingExecutor : IScanExecutor
  {
    private readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<ScanTrigger> triggers = [];

    public Task Started => started.Task;
    public IReadOnlyList<ScanTrigger> Triggers => triggers;
    public Exception? FailWith { get; set; }

    public void Release()
    {
      gate.TrySetResult();
    }

    public async Task ExecuteAsync(ScanTrigger trigger, CancellationToken cancellationToken = default)
    {
      triggers.Add(trigger);
      started.TrySetResult();
      await gate.Task;
      if (FailWith is not null) throw FailWith;
    }
  }
}
