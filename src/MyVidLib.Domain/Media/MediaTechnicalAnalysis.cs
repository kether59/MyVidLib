namespace MyVidLib.Domain.Media;

public sealed class MediaTechnicalAnalysis
{
    public Guid Id { get; set; }
    public Guid MediaFileId { get; set; }
    public string? ContainerFormat { get; set; }
    public string? ContainerFormatName { get; set; }
    public long? GlobalBitRate { get; set; }
    public int StreamCount { get; set; }
    public string FFprobeVersion { get; set; } = string.Empty;
    public long SourceSizeBytes { get; set; }
    public DateTime? SourceLastModifiedAt { get; set; }
    public DateTime SucceededAt { get; set; }

    public MediaFile MediaFile { get; set; } = null!;
    public ICollection<MediaStream> Streams { get; set; } = new List<MediaStream>();
}
