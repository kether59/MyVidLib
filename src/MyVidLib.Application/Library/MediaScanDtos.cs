using MyVidLib.Domain.Media;

namespace MyVidLib.Application.Library;

public sealed record MediaScanDto(
    Guid Id,
    Guid? MediaRootId,
    Guid? MediaRootOriginalId,
    string? MediaRootNameSnapshot,
    string? MediaRootPathSnapshot,
    ScanType ScanType,
    ScanStatus Status,
    DateTime StartedAt,
    DateTime? CompletedAt,
    int FilesDiscoveredCount,
    int FilesAddedCount,
    int FilesChangedCount,
    int FilesMarkedMissingCount,
    int ErrorCount)
{
    public string SourceDisplayName => MediaRootId is not null
        ? $"Source active — {MediaRootNameSnapshot ?? "identité indisponible"}"
        : MediaRootOriginalId is null || string.IsNullOrWhiteSpace(MediaRootNameSnapshot)
            ? "Source supprimée — identité indisponible"
            : $"Source supprimée — {MediaRootNameSnapshot}";
}

public sealed record MediaScanProgressDto(
    string RelativeDirectoryPath,
    int DirectoriesScanned,
    int FilesDiscoveredCount);
