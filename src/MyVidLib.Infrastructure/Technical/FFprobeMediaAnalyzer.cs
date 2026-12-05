using System.Collections.Concurrent;
using System.ComponentModel;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;
using MyVidLib.Infrastructure.Persistence;
using MyVidLib.Infrastructure.Technical;

namespace MyVidLib.Infrastructure.Technical;

public sealed class FFprobeMediaAnalyzer : IMediaTechnicalAnalysisService
{
    private const int MaximumConcurrentAnalyses = 2;
    private const int MaximumQueuedAnalyses = 2;
    private static readonly SemaphoreSlim AdmissionSlots =
        new(MaximumConcurrentAnalyses + MaximumQueuedAnalyses,
            MaximumConcurrentAnalyses + MaximumQueuedAnalyses);
    private static readonly SemaphoreSlim AnalysisSlots =
        new(MaximumConcurrentAnalyses, MaximumConcurrentAnalyses);
    private static readonly ConcurrentDictionary<Guid, byte> ActiveFiles = new();
    private static readonly ConcurrentDictionary<Guid, CancellationTokenSource> FileCancellations = new();

    private readonly IDbContextFactory<MyVidLibDbContext> _contextFactory;
    private readonly IFFprobeProcessRunner _processRunner;
    private readonly FFprobeJsonParser _parser;
    private readonly FFprobePathResolver _pathResolver;
    private readonly ILogger<FFprobeMediaAnalyzer> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _timeout;

    public FFprobeMediaAnalyzer(
        IDbContextFactory<MyVidLibDbContext> contextFactory,
        IFFprobeProcessRunner processRunner,
        FFprobeJsonParser parser,
        FFprobePathResolver pathResolver,
        ILogger<FFprobeMediaAnalyzer> logger,
        TimeProvider timeProvider,
        TimeSpan? timeout = null)
    {
        _contextFactory = contextFactory;
        _processRunner = processRunner;
        _parser = parser;
        _pathResolver = pathResolver;
        _logger = logger;
        _timeProvider = timeProvider;
        _timeout = timeout ?? TimeSpan.FromMinutes(3);
    }

    public async Task<MediaTechnicalRequestResult> AnalyzeAsync(
        Guid mediaFileId,
        bool manualReanalysis,
        IProgress<MediaTechnicalProgressDto>? progress,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!ActiveFiles.TryAdd(mediaFileId, 0))
        {
            return new MediaTechnicalRequestResult(
                MediaTechnicalRequestStatus.AlreadyActive,
                mediaFileId,
                "AlreadyActive",
                "This file is already being analyzed.");
        }

        if (!AdmissionSlots.Wait(0))
        {
            ActiveFiles.TryRemove(mediaFileId, out _);
            return new MediaTechnicalRequestResult(
                MediaTechnicalRequestStatus.Saturated,
                mediaFileId,
                "Saturated",
                "The FFprobe analysis capacity is full.");
        }

        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        FileCancellations[mediaFileId] = linkedSource;
        try
        {
            await AnalysisSlots.WaitAsync(linkedSource.Token).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = await AnalyzeCoreAsync(
                    mediaFileId,
                    manualReanalysis,
                    progress,
                    linkedSource.Token).ConfigureAwait(false);
                return result;
            }
            finally
            {
                AnalysisSlots.Release();
            }
        }
        catch (OperationCanceledException)
        {
            await MarkCancelledAsync(mediaFileId).ConfigureAwait(false);
            return new MediaTechnicalRequestResult(
                MediaTechnicalRequestStatus.Cancelled,
                mediaFileId,
                "Cancelled",
                "The analysis was cancelled.");
        }
        finally
        {
            FileCancellations.TryRemove(mediaFileId, out _);
            ActiveFiles.TryRemove(mediaFileId, out _);
            AdmissionSlots.Release();
        }
    }

    public void Cancel(Guid mediaFileId)
    {
        if (FileCancellations.TryGetValue(mediaFileId, out var source))
        {
            try { source.Cancel(); } catch (ObjectDisposedException) { }
        }
    }

    public async Task<int> AnalyzeEligibleAsync(
        IProgress<MediaTechnicalProgressDto>? progress,
        CancellationToken cancellationToken)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var files = await context.MediaFiles
            .Include(file => file.TechnicalAnalysis)
            .Include(file => file.TechnicalAttempt)
            .AsNoTracking()
            .Where(file => file.AvailabilityStatus != MediaFileAvailabilityStatus.Missing)
            .ToArrayAsync(cancellationToken).ConfigureAwait(false);

        var eligible = files.Where(file =>
            file.AvailabilityStatus != MediaFileAvailabilityStatus.Missing &&
            file.TechnicalAttempt?.Status != MediaTechnicalAttemptStatus.InProgress).ToArray();
        var completed = 0;
        foreach (var file in eligible)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var request = await AnalyzeAsync(
                file.Id,
                false,
                progress,
                cancellationToken).ConfigureAwait(false);
            if (request.Status is MediaTechnicalRequestStatus.Succeeded or MediaTechnicalRequestStatus.Failed)
            {
                completed++;
            }
        }

        return completed;
    }

    public async Task RecoverInterruptedAttemptsAsync(CancellationToken cancellationToken)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var interruptedAttempts = await context.MediaTechnicalAttempts
            .Where(attempt => attempt.Status == MediaTechnicalAttemptStatus.InProgress)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var attempt in interruptedAttempts)
        {
            attempt.Status = MediaTechnicalAttemptStatus.PendingRetry;
            attempt.ErrorCategory = "Interrupted";
            attempt.ErrorCode = "PROCESS_INTERRUPTED";
            attempt.ErrorMessageSafe = "The previous analysis was interrupted and can be retried.";
            attempt.NextAttemptAt = UtcNow();
        }

        if (interruptedAttempts.Count > 0)
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<MediaTechnicalCountersDto> GetCountersAsync(
        CancellationToken cancellationToken)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var files = await context.MediaFiles
            .Include(file => file.TechnicalAnalysis)
            .Include(file => file.TechnicalAttempt)
            .AsNoTracking()
            .ToArrayAsync(cancellationToken).ConfigureAwait(false);
        var eligibleFiles = files
            .Where(file => file.AvailabilityStatus != MediaFileAvailabilityStatus.Missing)
            .ToArray();

        return new MediaTechnicalCountersDto(
            eligibleFiles.Length,
            eligibleFiles.Count(file =>
                file.TechnicalAttempt is null ||
                file.TechnicalAttempt.Status is MediaTechnicalAttemptStatus.Pending or
                    MediaTechnicalAttemptStatus.PendingRetry),
            eligibleFiles.Count(file =>
                file.TechnicalAttempt?.Status == MediaTechnicalAttemptStatus.InProgress),
            files.Count(file => file.TechnicalAnalysis is not null),
            eligibleFiles.Count(file =>
                file.TechnicalAttempt?.Status == MediaTechnicalAttemptStatus.Failed),
            eligibleFiles.Count(file =>
                file.TechnicalAttempt?.Status is MediaTechnicalAttemptStatus.Unavailable or
                    MediaTechnicalAttemptStatus.ToolUnavailable),
            eligibleFiles.Count(file =>
                file.TechnicalAttempt?.Status == MediaTechnicalAttemptStatus.Cancelled));
    }

    public async Task<IReadOnlyList<MediaTechnicalViewDto>> GetAnalysesAsync(
        CancellationToken cancellationToken)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var files = await context.MediaFiles
            .AsNoTracking()
            .Include(file => file.TechnicalAttempt)
            .OrderBy(file => file.RelativePath)
            .ToArrayAsync(cancellationToken).ConfigureAwait(false);
        var analysisIds = await context.MediaTechnicalAnalyses
            .AsNoTracking()
            .Where(analysis => files.Select(file => file.Id).Contains(analysis.MediaFileId))
            .Include(analysis => analysis.Streams)
            .ToDictionaryAsync(analysis => analysis.MediaFileId, cancellationToken)
            .ConfigureAwait(false);

        return files.Select(file =>
        {
            analysisIds.TryGetValue(file.Id, out var analysis);
            var attempt = file.TechnicalAttempt;
            var streams = analysis?.Streams.Select(ToStreamDto).ToArray()
                ?? Array.Empty<MediaTechnicalStreamDto>();
            return new MediaTechnicalViewDto(
                file.Id,
                file.RelativePath,
                analysis?.ContainerFormat,
                analysis?.ContainerFormatName,
                file.DurationMs,
                analysis?.GlobalBitRate,
                analysis?.StreamCount ?? 0,
                analysis?.FFprobeVersion,
                streams,
                attempt?.Status ?? MediaTechnicalAttemptStatus.Pending,
                attempt?.LastSucceededAt,
                attempt?.ErrorCategory,
                attempt?.ErrorMessageSafe);
        }).ToArray();
    }

    private async Task<MediaTechnicalRequestResult> AnalyzeCoreAsync(
        Guid mediaFileId,
        bool manualReanalysis,
        IProgress<MediaTechnicalProgressDto>? progress,
        CancellationToken cancellationToken)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken)
            .ConfigureAwait(false);
        var file = await context.MediaFiles
            .Include(mediaFile => mediaFile.MediaRoot)
            .Include(mediaFile => mediaFile.TechnicalAnalysis)
            .Include(mediaFile => mediaFile.TechnicalAttempt)
            .SingleOrDefaultAsync(mediaFile => mediaFile.Id == mediaFileId, cancellationToken)
            .ConfigureAwait(false);
        if (file is null)
        {
            return Failed(mediaFileId, "NotFound", "The media file was not found.", MediaTechnicalAttemptStatus.Failed);
        }

        if (file.AvailabilityStatus == MediaFileAvailabilityStatus.Missing || file.MediaRoot is null)
        {
            await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.Unavailable,
                "Unavailable", "SOURCE_MISSING",
                "The media source is unavailable.", cancellationToken).ConfigureAwait(false);
            return Failed(mediaFileId, "Unavailable", "The media source is unavailable.",
                MediaTechnicalAttemptStatus.Unavailable);
        }

        string executable;
        try
        {
            executable = _pathResolver.Resolve();
        }
        catch (FFprobePathResolutionException exception)
        {
            var errorCode = exception.Status switch
            {
                FFprobeAvailabilityStatus.FileNotFound => "FFPROBE_NOT_FOUND",
                FFprobeAvailabilityStatus.NotConfigured => "FFPROBE_NOT_CONFIGURED",
                _ => "FFPROBE_UNAVAILABLE"
            };
            _logger.LogWarning(exception, "FFprobe executable is unavailable: {Status}.", exception.Status);
            await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.ToolUnavailable,
                "ToolUnavailable", errorCode, exception.Message, cancellationToken).ConfigureAwait(false);
            return Failed(mediaFileId, "ToolUnavailable", exception.Message,
                MediaTechnicalAttemptStatus.ToolUnavailable);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or
                                           PlatformNotSupportedException or
                                           IOException)
        {
            _logger.LogWarning(exception, "FFprobe executable is unavailable.");
            await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.ToolUnavailable,
                "ToolUnavailable", "FFPROBE_NOT_FOUND",
                "FFprobe is not configured or could not be found.", cancellationToken).ConfigureAwait(false);
            return Failed(mediaFileId, "ToolUnavailable",
                "FFprobe is not configured or could not be found.",
                MediaTechnicalAttemptStatus.ToolUnavailable);
        }

        var mediaPath = Path.Combine(
            file.MediaRoot.AbsolutePath,
            file.RelativePath.Replace('\\', Path.DirectorySeparatorChar));
        try
        {
            var before = new FileInfo(mediaPath);
            if (!before.Exists)
            {
                await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.Unavailable,
                    "Unavailable", "FILE_NOT_FOUND",
                    "The media file is no longer accessible.", cancellationToken).ConfigureAwait(false);
                return Failed(mediaFileId, "Unavailable", "The media file is no longer accessible.",
                    MediaTechnicalAttemptStatus.Unavailable);
            }

            var beforeSize = before.Length;
            var beforeModified = before.LastWriteTimeUtc;

            FFprobeProcessResult versionResult;
            try
            {
                versionResult = await _processRunner.RunAsync(
                    executable, string.Empty, _timeout, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is Win32Exception or
                                               UnauthorizedAccessException or
                                               IOException or
                                               InvalidOperationException or
                                               BadImageFormatException)
            {
                _logger.LogWarning(exception, "FFprobe executable could not be started.");
                var (errorCode, errorMessage) = GetStartFailure(exception);
                await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.ToolUnavailable,
                    "ToolUnavailable", errorCode, errorMessage, cancellationToken).ConfigureAwait(false);
                return Failed(mediaFileId, "ToolUnavailable", errorMessage,
                    MediaTechnicalAttemptStatus.ToolUnavailable);
            }
            catch (TimeoutException)
            {
                await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.TimedOut,
                    "TimedOut", "FFPROBE_TIMEOUT",
                    "FFprobe exceeded the analysis timeout.", CancellationToken.None)
                    .ConfigureAwait(false);
                return Failed(mediaFileId, "TimedOut", "FFprobe exceeded the analysis timeout.",
                    MediaTechnicalAttemptStatus.TimedOut);
            }

            var currentVersion = versionResult.RealVersion;
            if (versionResult.ExitCode != 0 || string.IsNullOrWhiteSpace(currentVersion))
            {
                await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.ToolUnavailable,
                    "ToolUnavailable", "INVALID_FFPROBE",
                    "FFprobe started but did not return a valid version.", cancellationToken)
                    .ConfigureAwait(false);
                return Failed(mediaFileId, "ToolUnavailable",
                    "FFprobe started but did not return a valid version.",
                    MediaTechnicalAttemptStatus.ToolUnavailable);
            }

            if (!manualReanalysis && !IsEligible(
                    file, currentVersion, beforeSize, beforeModified))
            {
                return new MediaTechnicalRequestResult(
                    MediaTechnicalRequestStatus.Skipped,
                    file.Id,
                    null,
                    "The successful analysis is still current.");
            }

            await SetAttemptAsync(
                context,
                file,
                MediaTechnicalAttemptStatus.InProgress,
                null,
                null,
                null,
                cancellationToken).ConfigureAwait(false);
            progress?.Report(new MediaTechnicalProgressDto(
                file.Id, file.RelativePath, 0, 1, MediaTechnicalAttemptStatus.InProgress));

            FFprobeProcessResult mediaResult;
            try
            {
                mediaResult = await _processRunner.RunAsync(
                    executable, mediaPath, _timeout, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is Win32Exception or
                                               UnauthorizedAccessException or
                                               IOException or
                                               InvalidOperationException or
                                               BadImageFormatException)
            {
                _logger.LogWarning(exception, "FFprobe executable could not be started.");
                var (errorCode, errorMessage) = GetStartFailure(exception);
                await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.ToolUnavailable,
                    "ToolUnavailable", errorCode, errorMessage, cancellationToken).ConfigureAwait(false);
                return Failed(mediaFileId, "ToolUnavailable", errorMessage,
                    MediaTechnicalAttemptStatus.ToolUnavailable);
            }
            catch (TimeoutException)
            {
                await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.TimedOut,
                    "TimedOut", "FFPROBE_TIMEOUT",
                    "FFprobe exceeded the analysis timeout.", CancellationToken.None)
                    .ConfigureAwait(false);
                return Failed(mediaFileId, "TimedOut", "FFprobe exceeded the analysis timeout.",
                    MediaTechnicalAttemptStatus.TimedOut);
            }

            if (mediaResult.ExitCode != 0)
            {
                var status = IsUnsupported(mediaResult.StandardError)
                    ? MediaTechnicalAttemptStatus.UnsupportedFormat
                    : MediaTechnicalAttemptStatus.Failed;
                await SetAttemptAsync(context, file, status, "ProcessError",
                    $"FFPROBE_EXIT_{mediaResult.ExitCode}",
                    "FFprobe could not analyze the media file.", cancellationToken)
                    .ConfigureAwait(false);
                return Failed(mediaFileId, "ProcessError",
                    "FFprobe could not analyze the media file.", status);
            }

            FFprobeResult parsed;
            try
            {
                parsed = _parser.Parse(mediaResult.StandardOutput);
            }
            catch (JsonException)
            {
                await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.InvalidJson,
                    "InvalidJson", "FFPROBE_INVALID_JSON",
                    "FFprobe returned invalid JSON.", cancellationToken).ConfigureAwait(false);
                return Failed(mediaFileId, "InvalidJson", "FFprobe returned invalid JSON.",
                    MediaTechnicalAttemptStatus.InvalidJson);
            }

            if (parsed.StreamCount == 0 && string.IsNullOrWhiteSpace(parsed.ContainerFormat))
            {
                await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.InvalidJson,
                    "InvalidJson", "FFPROBE_INCOMPLETE_JSON",
                    "FFprobe returned incomplete technical information.", cancellationToken)
                    .ConfigureAwait(false);
                return Failed(mediaFileId, "InvalidJson",
                    "FFprobe returned incomplete technical information.",
                    MediaTechnicalAttemptStatus.InvalidJson);
            }

            var after = new FileInfo(mediaPath);
            if (!after.Exists ||
                after.Length != beforeSize ||
                after.LastWriteTimeUtc != beforeModified)
            {
                await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.FileChangedDuringAnalysis,
                    "FileChangedDuringAnalysis", "FILE_CHANGED",
                    "The media file changed during analysis.", cancellationToken).ConfigureAwait(false);
                return Failed(mediaFileId, "FileChangedDuringAnalysis",
                    "The media file changed during analysis.",
                    MediaTechnicalAttemptStatus.FileChangedDuringAnalysis);
            }

            await ReplaceSuccessfulResultAsync(
                context,
                file,
                parsed,
                currentVersion,
                after.Length,
                after.LastWriteTimeUtc,
                cancellationToken).ConfigureAwait(false);
            progress?.Report(new MediaTechnicalProgressDto(
                file.Id, file.RelativePath, 1, 1, MediaTechnicalAttemptStatus.Succeeded));
            return new MediaTechnicalRequestResult(
                MediaTechnicalRequestStatus.Succeeded,
                file.Id);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (UnauthorizedAccessException)
        {
            var failureFile = await LoadFileForAttemptAsync(context, mediaFileId, cancellationToken)
                .ConfigureAwait(false);
            if (failureFile is not null)
            {
                await SetAttemptAsync(context, failureFile, MediaTechnicalAttemptStatus.Unavailable,
                    "Unavailable", "ACCESS_DENIED",
                    "The media file cannot be accessed.", cancellationToken).ConfigureAwait(false);
            }

            return Failed(mediaFileId, "Unavailable", "The media file cannot be accessed.",
                MediaTechnicalAttemptStatus.Unavailable);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected FFprobe analysis failure.");
            var failureFile = await LoadFileForAttemptAsync(context, mediaFileId, cancellationToken)
                .ConfigureAwait(false);
            if (failureFile is not null)
            {
                await SetAttemptAsync(context, failureFile, MediaTechnicalAttemptStatus.Failed,
                    "ProcessError", "UNEXPECTED",
                    "The technical analysis failed unexpectedly.", cancellationToken).ConfigureAwait(false);
            }

            return Failed(mediaFileId, "ProcessError", "The technical analysis failed unexpectedly.",
                MediaTechnicalAttemptStatus.Failed);
        }
    }

    private async Task ReplaceSuccessfulResultAsync(
        MyVidLibDbContext context,
        MediaFile file,
        FFprobeResult parsed,
        string ffprobeVersion,
        long sourceSize,
        DateTime sourceModified,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database
            .BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var analysis = file.TechnicalAnalysis;
            if (analysis is null)
            {
                analysis = new MediaTechnicalAnalysis
                {
                    Id = Guid.NewGuid(),
                    MediaFileId = file.Id,
                    MediaFile = file
                };
                context.MediaTechnicalAnalyses.Add(analysis);
                file.TechnicalAnalysis = analysis;
            }

            var oldStreams = await context.MediaStreams
                .Where(stream => stream.MediaTechnicalAnalysisId == analysis.Id)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            context.MediaStreams.RemoveRange(oldStreams);

            analysis.ContainerFormat = parsed.ContainerFormat;
            analysis.ContainerFormatName = parsed.ContainerFormatName;
            analysis.GlobalBitRate = parsed.GlobalBitRate;
            analysis.StreamCount = parsed.StreamCount;
            analysis.FFprobeVersion = ffprobeVersion;
            analysis.SourceSizeBytes = sourceSize;
            analysis.SourceLastModifiedAt = sourceModified;
            analysis.SucceededAt = UtcNow();

            foreach (var stream in parsed.Streams)
            {
                context.MediaStreams.Add(ToEntity(analysis, stream));
            }

            file.DurationMs = parsed.DurationMs;
            file.SizeBytes = sourceSize;
            file.SourceLastModifiedAt = sourceModified;

            var attempt = file.TechnicalAttempt;
            if (attempt is null)
            {
                attempt = new MediaTechnicalAttempt
                {
                    Id = Guid.NewGuid(),
                    MediaFileId = file.Id,
                    MediaFile = file
                };
                context.MediaTechnicalAttempts.Add(attempt);
                file.TechnicalAttempt = attempt;
            }

            attempt.Status = MediaTechnicalAttemptStatus.Succeeded;
            attempt.LastAttemptAt = UtcNow();
            attempt.LastSucceededAt = UtcNow();
            attempt.ErrorCategory = null;
            attempt.ErrorCode = null;
            attempt.ErrorMessageSafe = null;
            attempt.NextAttemptAt = null;

            await context.SaveChangesAsync(acceptAllChangesOnSuccess: false, cancellationToken)
                .ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            context.ChangeTracker.AcceptAllChanges();
        }
        catch
        {
            try
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            }
            finally
            {
                context.ChangeTracker.Clear();
            }

            throw;
        }
    }

    private async Task<MediaTechnicalAttempt> SetAttemptAsync(
        MyVidLibDbContext context,
        MediaFile file,
        MediaTechnicalAttemptStatus status,
        string? errorCategory,
        string? errorCode,
        string? errorMessage,
        CancellationToken cancellationToken)
    {
        var attempt = file.TechnicalAttempt;
        if (attempt is null)
        {
            attempt = new MediaTechnicalAttempt
            {
                Id = Guid.NewGuid(),
                MediaFileId = file.Id,
                MediaFile = file
            };
            context.MediaTechnicalAttempts.Add(attempt);
            file.TechnicalAttempt = attempt;
        }

        var wasInProgress = attempt.Status == MediaTechnicalAttemptStatus.InProgress;
        attempt.Status = status;
        attempt.LastAttemptAt = UtcNow();
        if (status == MediaTechnicalAttemptStatus.InProgress ||
            !wasInProgress)
        {
            attempt.AttemptCount++;
        }

        attempt.ErrorCategory = errorCategory;
        attempt.ErrorCode = errorCode;
        attempt.ErrorMessageSafe = errorMessage;
        if (status is MediaTechnicalAttemptStatus.TimedOut or
            MediaTechnicalAttemptStatus.Failed or
            MediaTechnicalAttemptStatus.PendingRetry or
            MediaTechnicalAttemptStatus.ToolUnavailable or
            MediaTechnicalAttemptStatus.Unavailable or
            MediaTechnicalAttemptStatus.InvalidJson or
            MediaTechnicalAttemptStatus.FileChangedDuringAnalysis or
            MediaTechnicalAttemptStatus.Cancelled)
        {
            attempt.NextAttemptAt = UtcNow().AddMinutes(Math.Min(60, 1 << Math.Min(attempt.AttemptCount, 6)));
        }
        else
        {
            attempt.NextAttemptAt = null;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return attempt;
    }

    private static async Task<MediaFile?> LoadFileForAttemptAsync(
        MyVidLibDbContext context,
        Guid mediaFileId,
        CancellationToken cancellationToken)
    {
        return context.MediaFiles.Local.FirstOrDefault(file => file.Id == mediaFileId) ??
            await context.MediaFiles
                .Include(file => file.TechnicalAttempt)
                .SingleOrDefaultAsync(file => file.Id == mediaFileId, cancellationToken)
                .ConfigureAwait(false);
    }

    private async Task MarkCancelledAsync(Guid mediaFileId)
    {
        await using var context = await _contextFactory.CreateDbContextAsync()
            .ConfigureAwait(false);
        var file = await context.MediaFiles
            .Include(mediaFile => mediaFile.TechnicalAttempt)
            .SingleOrDefaultAsync(mediaFile => mediaFile.Id == mediaFileId)
            .ConfigureAwait(false);
        if (file is not null)
        {
            await SetAttemptAsync(context, file, MediaTechnicalAttemptStatus.Cancelled,
                "Cancelled", "FFPROBE_CANCELLED",
                "The analysis was cancelled.", CancellationToken.None)
                .ConfigureAwait(false);
        }
    }

    private bool IsEligible(
        MediaFile file,
        string? ffprobeVersion,
        long currentSize,
        DateTime currentModified)
    {
        if (file.TechnicalAttempt?.Status == MediaTechnicalAttemptStatus.InProgress)
        {
            return false;
        }

        if (file.TechnicalAnalysis is null)
        {
            if (file.TechnicalAttempt?.Status == MediaTechnicalAttemptStatus.UnsupportedFormat)
            {
                return false;
            }

            return file.TechnicalAttempt?.NextAttemptAt is not DateTime nextAttempt ||
                nextAttempt <= UtcNow();
        }

        if (file.TechnicalAnalysis.SourceSizeBytes != currentSize)
        {
            return true;
        }

        if (file.TechnicalAnalysis.SourceLastModifiedAt != currentModified)
        {
            return true;
        }

        if (ffprobeVersion is not null &&
            !string.Equals(file.TechnicalAnalysis.FFprobeVersion,
                ffprobeVersion,
                StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (file.TechnicalAttempt?.Status == MediaTechnicalAttemptStatus.UnsupportedFormat)
        {
            return false;
        }

        return file.TechnicalAttempt?.NextAttemptAt is DateTime retryAt &&
            retryAt <= UtcNow();
    }

    private static bool IsUnsupported(string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return false;
        }

        return error.Contains("Invalid data found", StringComparison.OrdinalIgnoreCase) ||
            error.Contains("Unsupported", StringComparison.OrdinalIgnoreCase) ||
            error.Contains("not recognized", StringComparison.OrdinalIgnoreCase);
    }

    private static MediaTechnicalStreamDto ToStreamDto(MediaStream stream)
    {
        var video = stream as MediaVideoStream;
        var audio = stream as MediaAudioStream;
        var subtitle = stream as MediaSubtitleStream;
        return new MediaTechnicalStreamDto(
            stream.StreamIndex,
            stream.StreamType,
            stream.CodecName,
            stream.CodecLongName,
            stream.Language,
            stream.Title,
            video?.Width,
            video?.Height,
            video?.AverageFrameRate,
            video?.PixelFormat,
            stream.BitRate,
            video?.Profile,
            video is null ? null : video.IsPrimary,
            audio?.Channels,
            audio?.ChannelLayout,
            audio?.SampleRate,
            subtitle?.SubtitleKind,
            stream.DispositionJson,
            video?.ColorRange,
            video?.ColorSpace,
            video?.ColorTransfer,
            video?.ColorPrimaries,
            video?.HdrFormat);
    }

    private static MediaStream ToEntity(
        MediaTechnicalAnalysis analysis,
        FFprobeStreamResult stream)
    {
        var common = (MediaStream)(stream switch
        {
            FFprobeVideoStreamResult video => new MediaVideoStream
            {
                Width = video.Width,
                Height = video.Height,
                AverageFrameRate = video.AverageFrameRate,
                PixelFormat = video.PixelFormat,
                BitRate = video.BitRate,
                Profile = video.Profile,
                IsPrimary = video.IsPrimary,
                ColorRange = video.ColorRange,
                ColorSpace = video.ColorSpace,
                ColorTransfer = video.ColorTransfer,
                ColorPrimaries = video.ColorPrimaries,
                HdrFormat = video.HdrFormat
            },
            FFprobeAudioStreamResult audio => new MediaAudioStream
            {
                Channels = audio.Channels,
                ChannelLayout = audio.ChannelLayout,
                SampleRate = audio.SampleRate,
                BitRate = audio.BitRate
            },
            FFprobeSubtitleStreamResult subtitle => new MediaSubtitleStream
            {
                SubtitleKind = subtitle.SubtitleKind
            },
            _ => throw new InvalidOperationException("Unknown FFprobe stream type.")
        });

        common.Id = Guid.NewGuid();
        common.MediaTechnicalAnalysisId = analysis.Id;
        common.MediaTechnicalAnalysis = analysis;
        common.StreamIndex = stream.StreamIndex;
        common.StreamType = stream.StreamType;
        common.CodecName = stream.CodecName;
        common.CodecLongName = stream.CodecLongName;
        common.Language = stream.Language;
        common.Title = stream.Title;
        common.DispositionJson = stream.DispositionJson;
        return common;
    }

    private static MediaTechnicalRequestResult Failed(
        Guid id,
        string category,
        string message,
        MediaTechnicalAttemptStatus status) =>
        new(MediaTechnicalRequestStatus.Failed, id, category, message);

    private static (string ErrorCode, string ErrorMessage) GetStartFailure(Exception exception)
    {
        if (exception is BadImageFormatException ||
            exception is Win32Exception { NativeErrorCode: 193 or 216 or 8 })
        {
            return (
                "FFPROBE_ARCHITECTURE_INCOMPATIBLE",
                "The configured FFprobe executable is incompatible with this system's architecture.");
        }

        return (
            "FFPROBE_CANNOT_START",
            "FFprobe could not be executed. Check that the selected file is executable.");
    }

    private DateTime UtcNow() => _timeProvider.GetUtcNow().UtcDateTime;
}
