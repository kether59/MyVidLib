namespace MyVidLib.Infrastructure.Scanning;

public sealed class FileSystemWorkerCapacityException : InvalidOperationException
{
    public FileSystemWorkerCapacityException(string operationName)
        : base($"The bounded filesystem worker is full; '{operationName}' was not started.")
    {
    }
}
