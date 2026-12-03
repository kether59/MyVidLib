using MyVidLib.Infrastructure.Scanning;

namespace MyVidLib.Infrastructure.Tests;

public class BlockingFileSystemWorkerTests
{
    [Fact]
    public async Task RunAsync_LimitsConcurrencyAndStartsWaitingWorkAfterAWorkerReturns()
    {
        var worker = new BlockingFileSystemWorker();
        using var releaseOperations = new ManualResetEventSlim();
        var bothOperationsStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var thirdOperationStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var startedOperations = 0;
        var activeOperations = 0;
        var maximumActiveOperations = 0;

        Func<int> CreateOperation(bool isThird = false) => () =>
        {
            var active = Interlocked.Increment(ref activeOperations);
            UpdateMaximum(ref maximumActiveOperations, active);
            if (isThird)
            {
                thirdOperationStarted.TrySetResult(true);
            }

            if (Interlocked.Increment(ref startedOperations) == 2)
            {
                bothOperationsStarted.TrySetResult(true);
            }

            releaseOperations.Wait();
            Interlocked.Decrement(ref activeOperations);
            return active;
        };

        var first = worker.RunAsync("first", CreateOperation(), CancellationToken.None);
        var second = worker.RunAsync("second", CreateOperation(), CancellationToken.None);
        await bothOperationsStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var third = worker.RunAsync("third", CreateOperation(isThird: true), CancellationToken.None);
        Assert.False(thirdOperationStarted.Task.IsCompleted);

        releaseOperations.Set();
        await Task.WhenAll(first, second, third).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(2, maximumActiveOperations);
        Assert.True(thirdOperationStarted.Task.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task RunAsync_CancellingQueuedOperationDoesNotStartItOrReleaseBlockedWorkers()
    {
        var worker = new BlockingFileSystemWorker();
        using var releaseOperations = new ManualResetEventSlim();
        var bothOperationsStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var startedOperations = 0;
        var queuedOperationStarted = false;

        int BlockedOperation()
        {
            if (Interlocked.Increment(ref startedOperations) == 2)
            {
                bothOperationsStarted.TrySetResult(true);
            }

            releaseOperations.Wait();
            return 1;
        }

        var first = worker.RunAsync("first", BlockedOperation, CancellationToken.None);
        var second = worker.RunAsync("second", BlockedOperation, CancellationToken.None);
        await bothOperationsStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        using var cancellation = new CancellationTokenSource();
        var queued = worker.RunAsync(
            "queued",
            () =>
            {
                queuedOperationStarted = true;
                return 1;
            },
            cancellation.Token);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued);
        Assert.False(queuedOperationStarted);
        Assert.Equal(2, Volatile.Read(ref startedOperations));

        releaseOperations.Set();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, await worker.RunAsync("after-release", () => 1, CancellationToken.None));
    }

    [Fact]
    public async Task RunAsync_RejectsRequestsBeyondTheBoundedWaitingCapacity()
    {
        var worker = new BlockingFileSystemWorker();
        using var releaseOperations = new ManualResetEventSlim();
        var bothOperationsStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var startedOperations = 0;

        int BlockedOperation()
        {
            if (Interlocked.Increment(ref startedOperations) == 2)
            {
                bothOperationsStarted.TrySetResult(true);
            }

            releaseOperations.Wait();
            return 1;
        }

        var first = worker.RunAsync("first", BlockedOperation, CancellationToken.None);
        var second = worker.RunAsync("second", BlockedOperation, CancellationToken.None);
        await bothOperationsStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var third = worker.RunAsync("third", () => 1, CancellationToken.None);
        var fourth = worker.RunAsync("fourth", () => 1, CancellationToken.None);

        await Assert.ThrowsAsync<FileSystemWorkerCapacityException>(
            () => worker.RunAsync("overflow", () => 1, CancellationToken.None));

        releaseOperations.Set();
        await Task.WhenAll(first, second, third, fourth).WaitAsync(TimeSpan.FromSeconds(5));
    }

    private static void UpdateMaximum(ref int maximum, int value)
    {
        int current;
        do
        {
            current = Volatile.Read(ref maximum);
            if (value <= current)
            {
                return;
            }
        }
        while (Interlocked.CompareExchange(ref maximum, value, current) != current);
    }
}
