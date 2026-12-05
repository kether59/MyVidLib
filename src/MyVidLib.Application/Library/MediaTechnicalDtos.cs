using MyVidLib.Domain.Media;

namespace MyVidLib.Application.Library;

public sealed record FFprobeResult(
    string? ContainerFormat,
    string? ContainerFormatName,
    long? GlobalBitRate,
    int StreamCount,
    long? DurationMs,
    IReadOnlyList<FFprobeStreamResult> Streams);

public abstract record FFprobeStreamResult(
    int StreamIndex,
    MediaStreamType StreamType,
    string? CodecName,
    string? CodecLongName,
    string? Language,
    string? Title,
    string? DispositionJson);

public sealed record FFprobeVideoStreamResult(
    int StreamIndex,
    string? CodecName,
    string? CodecLongName,
    string? Language,
    string? Title,
    string? DispositionJson,
    int? Width,
    int? Height,
    double? AverageFrameRate,
    string? PixelFormat,
    long? BitRate,
    string? Profile,
    bool IsPrimary,
    string? ColorRange,
    string? ColorSpace,
    string? ColorTransfer,
    string? ColorPrimaries,
    string? HdrFormat)
    : FFprobeStreamResult(StreamIndex, MediaStreamType.Video, CodecName, CodecLongName, Language, Title, DispositionJson);

public sealed record FFprobeAudioStreamResult(
    int StreamIndex,
    string? CodecName,
    string? CodecLongName,
    string? Language,
    string? Title,
    string? DispositionJson,
    int? Channels,
    string? ChannelLayout,
    int? SampleRate,
    long? BitRate)
    : FFprobeStreamResult(StreamIndex, MediaStreamType.Audio, CodecName, CodecLongName, Language, Title, DispositionJson);

public sealed record FFprobeSubtitleStreamResult(
    int StreamIndex,
    string? CodecName,
    string? CodecLongName,
    string? Language,
    string? Title,
    string? DispositionJson,
    MediaSubtitleKind? SubtitleKind)
    : FFprobeStreamResult(StreamIndex, MediaStreamType.Subtitle, CodecName, CodecLongName, Language, Title, DispositionJson);

public enum MediaTechnicalRequestStatus
{
    Succeeded,
    AlreadyActive,
    Saturated,
    Cancelled,
    Failed,
    Skipped
}

public sealed record MediaTechnicalRequestResult(
    MediaTechnicalRequestStatus Status,
    Guid MediaFileId,
    string? ErrorCategory = null,
    string? ErrorMessage = null);

public sealed record MediaTechnicalProgressDto(
    Guid MediaFileId,
    string RelativePath,
    int Completed,
    int Total,
    MediaTechnicalAttemptStatus Status);

public sealed record MediaTechnicalCountersDto(
    int Eligible,
    int Pending,
    int InProgress,
    int Succeeded,
    int Failed,
    int Unavailable,
    int Cancelled);

public enum FFprobeAvailabilityStatus
{
    NotConfigured,
    FileNotFound,
    CannotStart,
    InvalidVersion,
    ArchitectureIncompatible,
    Available
}

public sealed record FFprobeAvailabilityDto(
    string? ConfiguredPath,
    FFprobeAvailabilityStatus Status,
    string Message,
    string? Version = null);

public sealed record MediaTechnicalViewDto(
    Guid MediaFileId,
    string RelativePath,
    string? ContainerFormat,
    string? ContainerFormatName,
    long? DurationMs,
    long? GlobalBitRate,
    int StreamCount,
    string? FFprobeVersion,
    IReadOnlyList<MediaTechnicalStreamDto> Streams,
    MediaTechnicalAttemptStatus Status,
    DateTime? LastSucceededAt,
    string? ErrorCategory,
    string? ErrorMessageSafe);

public sealed record MediaTechnicalStreamDto(
    int StreamIndex,
    MediaStreamType StreamType,
    string? CodecName,
    string? CodecLongName,
    string? Language,
    string? Title,
    int? Width,
    int? Height,
    double? AverageFrameRate,
    string? PixelFormat,
    long? BitRate,
    string? Profile,
    bool? IsPrimary,
    int? Channels,
    string? ChannelLayout,
    int? SampleRate,
    MediaSubtitleKind? SubtitleKind,
    string? DispositionJson,
    string? ColorRange,
    string? ColorSpace,
    string? ColorTransfer,
    string? ColorPrimaries,
    string? HdrFormat);
