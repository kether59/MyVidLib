using System.Collections.Concurrent;
using System.Security;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;
using MyVidLib.Infrastructure.Persistence;

namespace MyVidLib.Infrastructure.Scanning;

public sealed class MediaScannerService : IMediaScannerService
{
    private static readonly HashSet<string> SupportedExtensions = new(
        [
            ".avi", ".mp4", ".mkv", ".mpeg", ".mpg", ".mov", ".wmv",
            ".flv", ".m4v", ".ts", ".m2ts", ".webm", ".vob"
        ],
        StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<Guid, ScanGate> ScanGates = new();
    private static readonly TimeSpan MissingGracePeriod = TimeSpan.FromHours(24);
    private const int MissingScanThreshold = 3;
    private const int MaximumHistoryCount = 50;

    private readonly MyVidLibDbContext _context;
    private readonly IMediaRootPathService _pathService;
    private readonly ILogger<MediaScannerService> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly IBlockingFileSystemWorker _fileSystemWorker;

    public MediaScannerService(
        MyVidLibDbContext context,
        IMediaRootPathService pathService,
        ILogger<MediaScannerService> logger,
        TimeProvider timeProvider)
        : this(
            context,
            pathService,
            logger,
            timeProvider,
            new BlockingFileSystemWorker())
    {
    }

    public MediaScannerService(
        MyVidLibDbContext context,
        IMediaRootPathService pathService,
        ILogger<MediaScannerService> logger,
        TimeProvider timeProvider,
        IBlockingFileSystemWorker fileSystemWorker)
    {
        _context = context;
        _pathService = pathService;
        _logger = logger;
        _timeProvider = timeProvider;
        _fileSystemWorker = fileSystemWorker;
    }

    public async Task<MediaScanDto> ScanAsync(
        Guid mediaRootId,
        string? correlationId,
        IProgress<MediaScanProgressDto>? progress,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var scanGate = ScanGates.GetOrAdd(mediaRootId, static _ => new ScanGate());
        if (!scanGate.AdmissionSlots.Wait(0))
        {
            throw new MediaScanAlreadyActiveException(mediaRootId);
        }

        try
        {
            await scanGate.ScanLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                return await ScanRootAsync(
                        mediaRootId,
                        correlationId,
                        progress,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            finally
            {
                scanGate.ScanLock.Release();
            }
        }
        finally
        {
            scanGate.AdmissionSlots.Release();
        }
    }

    public async Task<IReadOnlyList<MediaScanDto>> GetRecentScansAsync(
        Guid mediaRootId,
        int count,
        CancellationToken cancellationToken)
    {
        ValidateHistoryCount(count);

        var scans = await _context.MediaScans
            .AsNoTracking()
            .Where(scan => scan.MediaRootId == mediaRootId)
            .OrderByDescending(scan => scan.StartedAt)
            .Take(count)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        return scans.Select(ToDto).ToArray();
    }

    public async Task<IReadOnlyList<MediaScanDto>> GetRecentOrphanedScansAsync(
        int count,
        CancellationToken cancellationToken)
    {
        ValidateHistoryCount(count);

        var scans = await _context.MediaScans
            .AsNoTracking()
            .Where(scan => scan.MediaRootId == null)
            .OrderByDescending(scan => scan.StartedAt)
            .Take(count)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        return scans.Select(ToDto).ToArray();
    }

    private static void ValidateHistoryCount(int count)
    {
        if (count is < 1 or > MaximumHistoryCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(count),
                $"The scan history count must be between 1 and {MaximumHistoryCount}.");
        }
    }

    private async Task<MediaScanDto> ScanRootAsync(
        Guid mediaRootId,
        string? correlationId,
        IProgress<MediaScanProgressDto>? progress,
        CancellationToken cancellationToken)
    {
        var mediaRoot = await _context.MediaRoots
            .SingleOrDefaultAsync(root => root.Id == mediaRootId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new MediaRootNotFoundException(mediaRootId);

        if (mediaRoot.AvailabilityStatus == MediaRootAvailabilityStatus.Disabled)
        {
            throw new MediaScanRootDisabledException(mediaRootId);
        }

        var startedAt = UtcNow();
        var scan = new MediaScan
        {
            Id = Guid.NewGuid(),
            ScanType = ScanType.Manual,
            Status = ScanStatus.Failed,
            StartedAt = startedAt,
            MediaRootId = mediaRootId,
            MediaRootOriginalId = mediaRoot.Id,
            MediaRootNameSnapshot = mediaRoot.Name,
            MediaRootPathSnapshot = mediaRoot.AbsolutePath,
            CorrelationId = correlationId
        };
        var rootScope = CreateScope(string.Empty, startedAt);
        scan.Scopes.Add(rootScope);
        _context.MediaScans.Add(scan);
        await _context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

        var pendingDirectories = new Queue<DirectoryEntry>();
        var completedScopes = new HashSet<string>(StringComparer.Ordinal);
        MediaScanScope? activeScope = rootScope;

        try
        {
            var availability = await _pathService
                .CheckAvailabilityAsync(mediaRoot.AbsolutePath, cancellationToken)
                .ConfigureAwait(false);
            mediaRoot.AvailabilityStatus = availability.Status;
            mediaRoot.AvailabilityDiagnostic = availability.Diagnostic;
            mediaRoot.ModifiedAt = UtcNow();

            if (availability.Status != MediaRootAvailabilityStatus.Accessible)
            {
                rootScope.EnumerationStatus = EnumerationStatus.Inaccessible;
                rootScope.CompletedAt = UtcNow();
                AddError(
                    scan,
                    ScanErrorSeverity.Error,
                    "root-unavailable",
                    "The media source is currently unavailable.",
                    "availability",
                    null);
                scan.Status = ScanStatus.Failed;
                scan.CompletedAt = UtcNow();
                await _context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
                return ToDto(scan);
            }

            var existingFiles = await _context.MediaFiles
                .Where(file => file.MediaRootId == mediaRootId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            var caseInsensitivePaths = mediaRoot.PathCaseMode == PathCaseMode.Insensitive;
            var filesByPath = new Dictionary<string, MediaFile>(StringComparer.Ordinal);
            foreach (var file in existingFiles)
            {
                var normalizedPath = NormalizeRelativePath(
                    file.RelativePath,
                    caseInsensitivePaths);
                if (!filesByPath.TryAdd(normalizedPath, file))
                {
                    throw new InvalidOperationException(
                        "Existing media paths conflict with the source's current case mode.");
                }
            }

            var observedPaths = new HashSet<string>(StringComparer.Ordinal);
            var directoryCount = 0;
            var hasEnumerationFailures = false;

            pendingDirectories.Enqueue(new DirectoryEntry(mediaRoot.AbsolutePath, string.Empty));

            while (pendingDirectories.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var directory = pendingDirectories.Dequeue();
                var relativeDirectoryPath = NormalizeRelativePath(
                    directory.RelativePath,
                    caseInsensitivePaths);
                var scope = directory.RelativePath.Length == 0
                    ? rootScope
                    : CreateScope(relativeDirectoryPath, UtcNow());
                if (!ReferenceEquals(scope, rootScope))
                {
                    _context.MediaScanScopes.Add(scope);
                    scan.Scopes.Add(scope);
                }

                activeScope = scope;
                try
                {
                    var entries = await EnumerateDirectoryAsync(
                            directory.AbsolutePath,
                            cancellationToken)
                        .ConfigureAwait(false);

                    foreach (var entry in entries)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var relativePath = Path.GetRelativePath(
                                mediaRoot.AbsolutePath,
                                entry)
                            .Replace(Path.AltDirectorySeparatorChar, '\\')
                            .Replace(Path.DirectorySeparatorChar, '\\')
                            .Normalize(NormalizationForm.FormC);
                        var normalizedPath = NormalizeRelativePath(
                            relativePath,
                            caseInsensitivePaths);
                        var extension = Path.GetExtension(entry);
                        var isSupportedFile = SupportedExtensions.Contains(extension);

                        FileAttributes attributes;
                        try
                        {
                            attributes = await _fileSystemWorker.RunAsync(
                                    "entry-attributes",
                                    () => File.GetAttributes(entry),
                                    cancellationToken)
                                .ConfigureAwait(false);
                        }
                        catch (Exception exception) when (IsFileSystemException(exception))
                        {
                            if (isSupportedFile)
                            {
                                observedPaths.Add(normalizedPath);
                            }

                            hasEnumerationFailures = true;
                            AddFileSystemError(scan, exception, relativePath, "entry-inspection");
                            continue;
                        }

                        if ((attributes & FileAttributes.ReparsePoint) != 0)
                        {
                            continue;
                        }

                        if ((attributes & FileAttributes.Directory) != 0)
                        {
                            pendingDirectories.Enqueue(
                                new DirectoryEntry(entry, relativePath));
                            continue;
                        }

                        if (!isSupportedFile)
                        {
                            continue;
                        }

                        observedPaths.Add(normalizedPath);
                        scan.FilesDiscoveredCount++;
                        try
                        {
                            var metadata = await _fileSystemWorker.RunAsync(
                                    "file-metadata",
                                    () =>
                                    {
                                        var fileInfo = new FileInfo(entry);
                                        fileInfo.Refresh();
                                        return fileInfo.Exists
                                            ? new FileMetadata(
                                                fileInfo.Length,
                                                fileInfo.LastWriteTimeUtc)
                                            : throw new FileNotFoundException(
                                                "The file disappeared during scanning.");
                                    },
                                    cancellationToken)
                                .ConfigureAwait(false);

                            UpsertObservedFile(
                                mediaRootId,
                                relativePath,
                                normalizedPath,
                                extension,
                                metadata.Length,
                                metadata.LastWriteTimeUtc,
                                filesByPath,
                                scan,
                                UtcNow());
                        }
                        catch (Exception exception) when (IsFileSystemException(exception))
                        {
                            MarkExistingFileObserved(
                                filesByPath,
                                normalizedPath,
                                UtcNow());
                            AddFileSystemError(scan, exception, relativePath, "file-metadata");
                        }
                    }

                    scope.EnumerationStatus = EnumerationStatus.Completed;
                    scope.CompletedAt = UtcNow();
                    completedScopes.Add(relativeDirectoryPath);
                    directoryCount++;
                    activeScope = null;
                    progress?.Report(new MediaScanProgressDto(
                        relativeDirectoryPath,
                        directoryCount,
                        scan.FilesDiscoveredCount));
                }
                catch (OperationCanceledException)
                {
                    scope.EnumerationStatus = EnumerationStatus.NotReached;
                    scope.CompletedAt = UtcNow();
                    throw;
                }
                catch (Exception exception) when (IsFileSystemException(exception))
                {
                    scope.EnumerationStatus = exception is UnauthorizedAccessException
                        ? EnumerationStatus.Inaccessible
                        : EnumerationStatus.Failed;
                    scope.CompletedAt = UtcNow();
                    hasEnumerationFailures = true;
                    AddFileSystemError(
                        scan,
                        exception,
                        directory.RelativePath,
                        "directory-enumeration");
                    activeScope = null;
                }
            }

            ReconcileMissingFiles(
                existingFiles,
                observedPaths,
                completedScopes,
                caseInsensitivePaths,
                scan,
                UtcNow());

            scan.Status = hasEnumerationFailures
                ? directoryCount == 0 ? ScanStatus.Failed : ScanStatus.Partial
                : ScanStatus.Completed;
            scan.CompletedAt = UtcNow();
            await _context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            return ToDto(scan);
        }
        catch (OperationCanceledException)
        {
            if (activeScope is not null)
            {
                activeScope.EnumerationStatus = EnumerationStatus.NotReached;
                activeScope.CompletedAt = UtcNow();
            }

            while (pendingDirectories.TryDequeue(out var directory))
            {
                var relativePath = NormalizeRelativePath(
                    directory.RelativePath,
                    mediaRoot.PathCaseMode == PathCaseMode.Insensitive);
                if (scan.Scopes.All(scope =>
                        !string.Equals(
                            scope.RelativeDirectoryPath,
                            relativePath,
                            StringComparison.Ordinal)))
                {
                    var scope = CreateScope(
                        relativePath,
                        UtcNow(),
                        EnumerationStatus.NotReached);
                    _context.MediaScanScopes.Add(scope);
                    scan.Scopes.Add(scope);
                }
            }

            scan.Status = ScanStatus.Cancelled;
            scan.CompletedAt = UtcNow();
            await _context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
        catch (Exception exception)
        {
            if (activeScope is not null)
            {
                activeScope.EnumerationStatus = EnumerationStatus.Failed;
                activeScope.CompletedAt = UtcNow();
            }

            AddError(
                scan,
                ScanErrorSeverity.Critical,
                "scan-failed",
                "The scan could not be completed.",
                "scan",
                null);
            scan.Status = ScanStatus.Failed;
            scan.CompletedAt = UtcNow();
            _logger.LogError(
                exception,
                "Media scan {ScanId} failed.",
                scan.Id);
            try
            {
                await _context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception persistenceException)
            {
                _logger.LogError(
                    persistenceException,
                    "Failed to persist failure state for media scan {ScanId}.",
                    scan.Id);
                throw new AggregateException(
                    "The scan failed and its failure state could not be persisted.",
                    exception,
                    persistenceException);
            }

            throw;
        }
    }

    private async Task<string[]> EnumerateDirectoryAsync(
        string absolutePath,
        CancellationToken cancellationToken)
    {
        return await _fileSystemWorker.RunAsync(
                    "directory-enumeration",
                    () =>
                    {
                        var entries = new List<string>();
                        foreach (var entry in Directory.EnumerateFileSystemEntries(absolutePath))
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            entries.Add(entry);
                        }

                        return entries.ToArray();
                    },
                    cancellationToken).ConfigureAwait(false);
    }

    private void UpsertObservedFile(
        Guid mediaRootId,
        string relativePath,
        string normalizedPath,
        string extension,
        long sizeBytes,
        DateTime sourceLastModifiedAt,
        IDictionary<string, MediaFile> filesByPath,
        MediaScan scan,
        DateTime observedAt)
    {
        if (!filesByPath.TryGetValue(normalizedPath, out var file))
        {
            file = new MediaFile
            {
                Id = Guid.NewGuid(),
                MediaRootId = mediaRootId,
                RelativePath = relativePath,
                NormalizedRelativePath = normalizedPath,
                Name = Path.GetFileName(relativePath),
                Extension = extension.ToLowerInvariant(),
                SizeBytes = sizeBytes,
                SourceLastModifiedAt = sourceLastModifiedAt,
                AvailabilityStatus = MediaFileAvailabilityStatus.Present,
                LastSeenAt = observedAt,
                LastVerifiedAt = observedAt
            };
            _context.MediaFiles.Add(file);
            filesByPath.Add(normalizedPath, file);
            scan.FilesAddedCount++;
            return;
        }

        if (file.SizeBytes != sizeBytes
                    || file.SourceLastModifiedAt != sourceLastModifiedAt)
        {
            scan.FilesChangedCount++;
        }

        file.RelativePath = relativePath;
        file.NormalizedRelativePath = normalizedPath;
        file.Name = Path.GetFileName(relativePath);
        file.Extension = extension.ToLowerInvariant();
        file.SizeBytes = sizeBytes;
        file.SourceLastModifiedAt = sourceLastModifiedAt;
        MarkFileObserved(file, observedAt);
    }

    private static void MarkExistingFileObserved(
        IReadOnlyDictionary<string, MediaFile> filesByPath,
        string normalizedPath,
        DateTime observedAt)
    {
        if (filesByPath.TryGetValue(normalizedPath, out var file))
        {
            file.NormalizedRelativePath = normalizedPath;
            MarkFileObserved(file, observedAt);
        }
    }

    private static void MarkFileObserved(MediaFile file, DateTime observedAt)
    {
        file.AvailabilityStatus = MediaFileAvailabilityStatus.Present;
        file.LastSeenAt = observedAt;
        file.LastVerifiedAt = observedAt;
        file.ConsecutiveMissingScans = 0;
        file.FirstMissingAt = null;
    }

    private static void ReconcileMissingFiles(
        IEnumerable<MediaFile> existingFiles,
        ISet<string> observedPaths,
        ISet<string> completedScopes,
        bool caseInsensitivePaths,
        MediaScan scan,
        DateTime verifiedAt)
    {
        foreach (var file in existingFiles)
        {
            if (observedPaths.Contains(NormalizeRelativePath(
                    file.RelativePath,
                    caseInsensitivePaths)))
            {
                continue;
            }

            var parentDirectory = GetParentDirectoryPath(file.RelativePath);
            var normalizedParent = NormalizeRelativePath(
                parentDirectory,
                caseInsensitivePaths);
            if (!completedScopes.Contains(normalizedParent))
            {
                continue;
            }

            var wasMissing = file.AvailabilityStatus == MediaFileAvailabilityStatus.Missing;
            file.ConsecutiveMissingScans = Math.Min(
                file.ConsecutiveMissingScans + 1,
                MissingScanThreshold);
            file.FirstMissingAt ??= verifiedAt;
            file.LastVerifiedAt = verifiedAt;

            if (file.ConsecutiveMissingScans >= MissingScanThreshold
                && verifiedAt - file.FirstMissingAt.Value >= MissingGracePeriod)
            {
                file.AvailabilityStatus = MediaFileAvailabilityStatus.Missing;
                if (!wasMissing)
                {
                    scan.FilesMarkedMissingCount++;
                }
            }
        }
    }

    private void AddFileSystemError(
        MediaScan scan,
        Exception exception,
        string? relativePath,
        string phase)
    {
        var errorCode = exception is UnauthorizedAccessException or SecurityException
            ? "access-denied"
            : "io-error";
        AddError(
            scan,
            ScanErrorSeverity.Warning,
            errorCode,
            "The filesystem entry could not be read.",
            phase,
            string.IsNullOrEmpty(relativePath) ? null : relativePath);
        _logger.LogWarning(
            "Media scan {ScanId} encountered {ErrorCode} during {Phase}.",
            scan.Id,
            errorCode,
            phase);
    }

    private void AddError(
        MediaScan scan,
        ScanErrorSeverity severity,
        string errorCode,
        string safeMessage,
        string phase,
        string? relativePath)
    {
        var error = new MediaScanError
        {
            Id = Guid.NewGuid(),
            MediaScanId = scan.Id,
            Severity = severity,
            ErrorCode = errorCode,
            SafeMessage = safeMessage,
            Phase = phase,
            RelativePath = relativePath,
            OccurredAt = UtcNow()
        };
        _context.MediaScanErrors.Add(error);
        scan.Errors.Add(error);
        scan.ErrorCount++;
    }

    private DateTime UtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }

    private static MediaScanScope CreateScope(
        string relativePath,
        DateTime startedAt,
        EnumerationStatus status = EnumerationStatus.NotReached)
    {
        return new MediaScanScope
        {
            Id = Guid.NewGuid(),
            RelativeDirectoryPath = relativePath,
            EnumerationStatus = status,
            StartedAt = startedAt,
            CompletedAt = status == EnumerationStatus.NotReached ? null : startedAt
        };
    }

    private static string NormalizeRelativePath(
        string relativePath,
        bool caseInsensitivePaths)
    {
        var normalized = relativePath
            .Replace('/', '\\')
            .Normalize(NormalizationForm.FormC);
        return caseInsensitivePaths
            ? normalized.ToUpperInvariant()
            : normalized;
    }

    private static string GetParentDirectoryPath(string relativePath)
    {
        var separatorIndex = relativePath.LastIndexOf('\\');
        return separatorIndex < 0 ? string.Empty : relativePath[..separatorIndex];
    }

    private static bool IsFileSystemException(Exception exception)
    {
        return exception is IOException
            or UnauthorizedAccessException
            or SecurityException
            or ArgumentException;
    }

    private static MediaScanDto ToDto(MediaScan scan)
    {
        return new MediaScanDto(
            scan.Id,
            scan.MediaRootId,
            scan.MediaRootOriginalId,
            scan.MediaRootNameSnapshot,
            scan.MediaRootPathSnapshot,
            scan.ScanType,
            scan.Status,
            scan.StartedAt,
            scan.CompletedAt,
            scan.FilesDiscoveredCount,
            scan.FilesAddedCount,
            scan.FilesChangedCount,
            scan.FilesMarkedMissingCount,
            scan.ErrorCount);
    }

    private sealed record DirectoryEntry(string AbsolutePath, string RelativePath);

    private sealed record FileMetadata(long Length, DateTime LastWriteTimeUtc);

    private sealed class ScanGate
    {
        public SemaphoreSlim ScanLock { get; } = new(1, 1);

        public SemaphoreSlim AdmissionSlots { get; } = new(2, 2);
    }
}
