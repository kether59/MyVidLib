namespace MyVidLib.Infrastructure.Scanning;

public sealed class BlockingFileSystemWorker : IBlockingFileSystemWorker
{
    private const int MaximumConcurrentOperations = 2;
    private const int MaximumQueuedOperations = 2;

    private readonly SemaphoreSlim _operationSlots =
        new(MaximumConcurrentOperations, MaximumConcurrentOperations);
    private readonly SemaphoreSlim _admissionSlots = new(
        MaximumConcurrentOperations + MaximumQueuedOperations,
        MaximumConcurrentOperations + MaximumQueuedOperations);

    public async Task<T> RunAsync<T>(
        string operationName,
        Func<T> operation,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName);
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_admissionSlots.Wait(0))
        {
            throw new FileSystemWorkerCapacityException(operationName);
        }

        try
        {
            await _operationSlots.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                T result;
                try
                {
                    result = await Task.Run(operation, CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch when (cancellationToken.IsCancellationRequested)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    throw;
                }

                cancellationToken.ThrowIfCancellationRequested();
                return result;
            }
            finally
            {
                _operationSlots.Release();
            }
        }
        finally
        {
            _admissionSlots.Release();
        }
    }
}
