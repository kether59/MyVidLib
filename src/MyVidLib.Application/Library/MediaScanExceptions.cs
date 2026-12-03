namespace MyVidLib.Application.Library;

public sealed class MediaScanRootDisabledException : Exception
{
    public MediaScanRootDisabledException(Guid mediaRootId)
        : base($"Media root '{mediaRootId}' is disabled.")
    {
    }
}
