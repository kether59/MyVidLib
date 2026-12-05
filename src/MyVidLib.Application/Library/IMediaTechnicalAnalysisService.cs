namespace MyVidLib.Application.Library;

public interface IMediaTechnicalAnalysisService
{
    Task<MediaTechnicalRequestResult> AnalyzeAsync(
        Guid mediaFileId,
        bool manualReanalysis,
        IProgress<MediaTechnicalProgressDto>? progress,
        CancellationToken cancellationToken);

    Task<MediaTechnicalCountersDto> GetCountersAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MediaTechnicalViewDto>> GetAnalysesAsync(
        CancellationToken cancellationToken);

    Task<int> AnalyzeEligibleAsync(
        IProgress<MediaTechnicalProgressDto>? progress,
        CancellationToken cancellationToken);

    Task RecoverInterruptedAttemptsAsync(CancellationToken cancellationToken);

    void Cancel(Guid mediaFileId);
}
