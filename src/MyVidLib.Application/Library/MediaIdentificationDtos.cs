using MyVidLib.Domain.Media;

namespace MyVidLib.Application.Library;

public sealed record MediaIdentificationProposalDto(
    Guid Id,
    Guid MediaFileId,
    string? MediaRootName,
    string FileName,
    string RelativePath,
    long SizeBytes,
    MediaFileAvailabilityStatus AvailabilityStatus,
    string? SuggestedTitle,
    int? SuggestedReleaseYear,
    WorkType? SuggestedWorkType,
    string? SuggestedSeriesTitle,
    int? SuggestedSeasonNumber,
    SeasonKind? SuggestedSeasonKind,
    int? SuggestedEpisodeNumber,
    EpisodeType? SuggestedEpisodeType,
    IReadOnlyList<string> Evidence,
    IReadOnlyList<string> AmbiguousFields,
    MediaIdentificationStatus Status,
    string ParserVersion,
    bool IsManuallyEdited,
    DateTime CreatedAt,
    DateTime LastAnalyzedAt,
    Guid? ResolvedMediaWorkId);

public sealed record MediaFileIdentificationInputDto(
    Guid MediaFileId,
    string Name,
    string RelativePath);

public sealed record MediaWorkOptionDto(
    Guid Id,
    string Title,
    WorkType WorkType,
    bool HasActivePrimary);

public sealed record MediaIdentificationEditDto(
    string? Title,
    int? ReleaseYear,
    WorkType? WorkType,
    string? SeriesTitle,
    int? SeasonNumber,
    SeasonKind? SeasonKind,
    int? EpisodeNumber,
    EpisodeType? EpisodeType);

public sealed record NewEpisodeResolutionDto(
    string Title,
    Guid? SeriesWorkId,
    string? NewSeriesTitle,
    SeasonKind SeasonKind,
    int? SeasonNumber,
    int? EpisodeNumber,
    EpisodeType EpisodeType);
