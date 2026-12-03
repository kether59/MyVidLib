using MyVidLib.Domain.Media;

namespace MyVidLib.Application.Library;

public sealed record MediaScanDto(
    Guid Id,
    Guid? MediaRootId,
    ScanType ScanType,
    ScanStatus Status,
    DateTime StartedAt,
    DateTime? CompletedAt,
    int FilesDiscoveredCount,
    int FilesAddedCount,
    int FilesChangedCount,
    int FilesMarkedMissingCount,
    int ErrorCount);

public sealed record MediaScanProgressDto(
    string RelativeDirectoryPath,
    int DirectoriesScanned,
    int FilesDiscoveredCount);
