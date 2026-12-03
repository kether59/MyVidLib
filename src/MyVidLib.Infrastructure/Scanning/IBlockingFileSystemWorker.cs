namespace MyVidLib.Infrastructure.Scanning;

public interface IBlockingFileSystemWorker
{
    Task<T> RunAsync<T>(
        string operationName,
        Func<T> operation,
        CancellationToken cancellationToken);
}
