using MyVidLib.Application.Library;

namespace MyVidLib.Infrastructure.Technical;

public sealed class FFprobePathResolutionException : Exception
{
    public FFprobePathResolutionException(
        FFprobeAvailabilityStatus status,
        string message,
        string? path = null)
        : base(message)
    {
        Status = status;
        ExecutablePath = path;
    }

    public FFprobeAvailabilityStatus Status { get; }

    public string? ExecutablePath { get; }
}
