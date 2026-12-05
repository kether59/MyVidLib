namespace MyVidLib.Domain.Media;

public enum MediaStreamType
{
    Video,
    Audio,
    Subtitle
}

public enum MediaSubtitleKind
{
    Text,
    Image
}

public abstract class MediaStream
{
    public Guid Id { get; set; }
    public Guid MediaTechnicalAnalysisId { get; set; }
    public int StreamIndex { get; set; }
    public MediaStreamType StreamType { get; set; }
    public string? CodecName { get; set; }
    public string? CodecLongName { get; set; }
    public string? Language { get; set; }
    public string? Title { get; set; }
    public string? DispositionJson { get; set; }

    public virtual MediaTechnicalAnalysis MediaTechnicalAnalysis { get; set; } = null!;
}

public sealed class MediaVideoStream : MediaStream
{
    public int? Width { get; set; }
    public int? Height { get; set; }
    public double? AverageFrameRate { get; set; }
    public string? PixelFormat { get; set; }
    public long? BitRate { get; set; }
    public string? Profile { get; set; }
    public bool IsPrimary { get; set; }
    public string? ColorRange { get; set; }
    public string? ColorSpace { get; set; }
    public string? ColorTransfer { get; set; }
    public string? ColorPrimaries { get; set; }
    public string? HdrFormat { get; set; }
}

public sealed class MediaAudioStream : MediaStream
{
    public int? Channels { get; set; }
    public string? ChannelLayout { get; set; }
    public int? SampleRate { get; set; }
    public long? BitRate { get; set; }
}

public sealed class MediaSubtitleStream : MediaStream
{
    public MediaSubtitleKind? SubtitleKind { get; set; }
}
