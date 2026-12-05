namespace MyVidLib.Domain.Media;

public enum MediaTechnicalAttemptStatus
{
    Pending,
    InProgress,
    Succeeded,
    Failed,
    Unavailable,
    ToolUnavailable,
    TimedOut,
    Cancelled,
    InvalidJson,
    UnsupportedFormat,
    FileChangedDuringAnalysis,
    PendingRetry
}

public sealed class MediaTechnicalAttempt
{
    public Guid Id { get; set; }
    public Guid MediaFileId { get; set; }
    public MediaTechnicalAttemptStatus Status { get; set; }
    public DateTime LastAttemptAt { get; set; }
    public DateTime? LastSucceededAt { get; set; }
    public string? ErrorCategory { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessageSafe { get; set; }
    public int AttemptCount { get; set; }
    public DateTime? NextAttemptAt { get; set; }

    public MediaFile MediaFile { get; set; } = null!;
}
