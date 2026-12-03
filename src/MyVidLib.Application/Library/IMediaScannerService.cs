namespace MyVidLib.Application.Library;

public interface IMediaScannerService
{
    Task<MediaScanDto> ScanAsync(
        Guid mediaRootId,
        string? correlationId,
        IProgress<MediaScanProgressDto>? progress,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MediaScanDto>> GetRecentScansAsync(
        Guid mediaRootId,
        int count,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MediaScanDto>> GetRecentOrphanedScansAsync(
        int count,
        CancellationToken cancellationToken);
}
