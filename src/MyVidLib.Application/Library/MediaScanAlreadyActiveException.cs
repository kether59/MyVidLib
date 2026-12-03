namespace MyVidLib.Application.Library;

public sealed class MediaScanAlreadyActiveException : Exception
{
    public MediaScanAlreadyActiveException(Guid mediaRootId)
        : base($"A scan is already active or queued for media root '{mediaRootId}'.")
    {
    }
}
