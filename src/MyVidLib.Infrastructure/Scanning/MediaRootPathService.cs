using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Concurrent;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Scanning;

public sealed partial class MediaRootPathService : IMediaRootPathService
{
    private static readonly char[] Separators = ['\\', '/'];
    private static readonly ConcurrentDictionary<string, object> ActiveProbes = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, DateTimeOffset> ProbeCooldowns =
        new(StringComparer.Ordinal);
    private readonly TimeSpan _availabilityTimeout;
    private readonly TimeSpan _retryCooldown;
    private readonly Func<string, CancellationToken, MediaRootAvailabilityProbe> _availabilityProbe;
    private readonly IBlockingFileSystemWorker _fileSystemWorker;

    public MediaRootPathService()
        : this(new BlockingFileSystemWorker())
    {
    }

    public MediaRootPathService(IBlockingFileSystemWorker fileSystemWorker)
        : this(
            TimeSpan.FromSeconds(5),
            TimeSpan.FromSeconds(30),
            ProbeAvailabilityCore,
            fileSystemWorker)
    {
    }

    public MediaRootPathService(
        TimeSpan availabilityTimeout,
        Func<string, CancellationToken, MediaRootAvailabilityProbe> availabilityProbe)
        : this(
            availabilityTimeout,
            TimeSpan.FromSeconds(30),
            availabilityProbe,
            new BlockingFileSystemWorker())
    {
    }

    public MediaRootPathService(
        TimeSpan availabilityTimeout,
        TimeSpan retryCooldown,
        Func<string, CancellationToken, MediaRootAvailabilityProbe> availabilityProbe)
        : this(
            availabilityTimeout,
            retryCooldown,
            availabilityProbe,
            new BlockingFileSystemWorker())
    {
    }

    public MediaRootPathService(
        TimeSpan availabilityTimeout,
        TimeSpan retryCooldown,
        Func<string, CancellationToken, MediaRootAvailabilityProbe> availabilityProbe,
        IBlockingFileSystemWorker fileSystemWorker)
    {
        if (availabilityTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(availabilityTimeout),
                "The availability timeout must be positive.");
        }
        if (retryCooldown <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(retryCooldown),
                "The retry cooldown must be positive.");
        }

        _availabilityTimeout = availabilityTimeout;
        _retryCooldown = retryCooldown;
        _availabilityProbe = availabilityProbe
            ?? throw new ArgumentNullException(nameof(availabilityProbe));
        _fileSystemWorker = fileSystemWorker
            ?? throw new ArgumentNullException(nameof(fileSystemWorker));
    }

    [GeneratedRegex(
        @"^[A-Za-z]:\\$|^[A-Za-z]:\\.*",
        RegexOptions.CultureInvariant)]
    private static partial Regex DrivePathRegex();

    [GeneratedRegex(
        @"^\\\\[^\\]+\\[^\\]+(?:\\.*)?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex UncPathRegex();

    [GeneratedRegex(
        @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\..*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReservedNameRegex();

    public Task<string> NormalizeAndValidateAsync(
        string absolutePath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(absolutePath))
        {
            throw new ArgumentException("The source path is required.", nameof(absolutePath));
        }

        var canonical = absolutePath.Trim().Replace('/', '\\');
        canonical = canonical.Normalize(NormalizationForm.FormC);

        if (!DrivePathRegex().IsMatch(canonical)
            && !UncPathRegex().IsMatch(canonical))
        {
            throw new ArgumentException(
                "The source path must be an absolute Windows drive path or UNC path.",
                nameof(absolutePath));
        }

        var invalidCharacters = new[] { '<', '>', ':', '|', '"', '?', '*' };
        var components = canonical.Split(
            Separators,
            StringSplitOptions.RemoveEmptyEntries);
        var normalizedComponents = new List<string>(components.Length);

        for (var index = 0; index < components.Length; index++)
        {
            var component = components[index];
            var isDrivePrefix = index == 0
                && canonical.Length >= 2
                && char.IsLetter(canonical[0])
                && canonical[1] == ':'
                && component.Equals(canonical[..2], StringComparison.OrdinalIgnoreCase);
            if (isDrivePrefix)
            {
                normalizedComponents.Add(char.ToUpperInvariant(component[0]) + ":");
                continue;
            }
            if (component == ".")
            {
                continue;
            }
            if (component == "..")
            {
                throw new ArgumentException(
                    "The source path cannot contain parent-directory segments.",
                    nameof(absolutePath));
            }
            if (component.IndexOfAny(invalidCharacters) >= 0)
            {
                throw new ArgumentException(
                    "The source path contains a character that is invalid on Windows.",
                    nameof(absolutePath));
            }
            if (component.EndsWith('.') || component.EndsWith(' '))
            {
                throw new ArgumentException(
                    "A source path component cannot end with a dot or a space.",
                    nameof(absolutePath));
            }
            if (ReservedNameRegex().IsMatch(component))
            {
                throw new ArgumentException(
                    "The source path contains a reserved Windows device name.",
                    nameof(absolutePath));
            }

            normalizedComponents.Add(component);
        }

        if (DrivePathRegex().IsMatch(canonical)
            && normalizedComponents.Count == 1
            && normalizedComponents[0].Length == 1)
        {
            canonical = normalizedComponents[0] + ":\\";
        }
        else
        {
            canonical = RebuildCanonicalPath(canonical, normalizedComponents);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(canonical);
    }

    public async Task<MediaRootAvailabilityProbe> CheckAvailabilityAsync(
        string absolutePath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var key = NormalizeProbeKey(absolutePath);
        if (ProbeCooldowns.TryGetValue(key, out var cooldownUntil)
            && DateTimeOffset.UtcNow < cooldownUntil)
        {
            return GetTimeoutProbe(absolutePath);
        }
        if (ProbeCooldowns.TryGetValue(key, out _))
        {
            ProbeCooldowns.TryRemove(key, out _);
        }

        var probeIdentity = new object();
        if (!ActiveProbes.TryAdd(key, probeIdentity))
        {
            return GetBusyProbe(absolutePath);
        }

        Task<MediaRootAvailabilityProbe>? probeTask = null;
        try
        {
            probeTask = _fileSystemWorker.RunAsync(
                    "availability-probe",
                    () => _availabilityProbe(absolutePath, cancellationToken),
                    cancellationToken);
            _ = probeTask.ContinueWith(
                completedTask =>
                {
                    if (completedTask.IsFaulted)
                    {
                        _ = completedTask.Exception;
                    }

                    ((ICollection<KeyValuePair<string, object>>)ActiveProbes)
                        .Remove(new KeyValuePair<string, object>(key, probeIdentity));
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);

            var timeoutTask = Task.Delay(_availabilityTimeout);
            var cancellationSignal = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            using var cancellationRegistration = cancellationToken.Register(
                () => cancellationSignal.TrySetResult(true));
            var completedTask = cancellationToken.CanBeCanceled
                ? await Task.WhenAny(
                        probeTask,
                        timeoutTask,
                        cancellationSignal.Task)
                    .ConfigureAwait(false)
                : await Task.WhenAny(probeTask, timeoutTask).ConfigureAwait(false);

            if (completedTask != probeTask)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    await probeTask.ConfigureAwait(false);
                }

                ProbeCooldowns[key] = DateTimeOffset.UtcNow.Add(_retryCooldown);
                return GetTimeoutProbe(absolutePath);
            }

            var result = await probeTask.ConfigureAwait(false);
            ProbeCooldowns.TryRemove(key, out _);
            return result;
        }
        catch (OperationCanceledException)
        {
            ProbeCooldowns.TryRemove(key, out _);
            throw;
        }
        catch (FileSystemWorkerCapacityException)
        {
            ProbeCooldowns.TryRemove(key, out _);
            throw;
        }
        catch (UnauthorizedAccessException)
        {
            ProbeCooldowns.TryRemove(key, out _);
            return new MediaRootAvailabilityProbe(
                MediaRootAvailabilityStatus.Inaccessible,
                MediaRootAvailabilityDiagnostic.AccessDenied);
        }
        catch (IOException) when (absolutePath.StartsWith(@"\\", StringComparison.Ordinal))
        {
            ProbeCooldowns.TryRemove(key, out _);
            return new MediaRootAvailabilityProbe(
                MediaRootAvailabilityStatus.Inaccessible,
                MediaRootAvailabilityDiagnostic.NetworkUnavailable);
        }
        catch (IOException)
        {
            ProbeCooldowns.TryRemove(key, out _);
            return new MediaRootAvailabilityProbe(
                MediaRootAvailabilityStatus.Inaccessible,
                MediaRootAvailabilityDiagnostic.RemovableUnavailable);
        }
        catch (Exception)
        {
            ProbeCooldowns.TryRemove(key, out _);
            return new MediaRootAvailabilityProbe(
                MediaRootAvailabilityStatus.Unknown,
                MediaRootAvailabilityDiagnostic.Unknown);
        }
        finally
        {
            if (probeTask is null)
            {
                ((ICollection<KeyValuePair<string, object>>)ActiveProbes)
                    .Remove(new KeyValuePair<string, object>(key, probeIdentity));
            }
        }
    }

    private static MediaRootAvailabilityProbe ProbeAvailabilityCore(
        string absolutePath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            if (!Directory.Exists(absolutePath))
            {
                return GetUnavailableProbe(absolutePath);
            }

            Directory.EnumerateFileSystemEntries(absolutePath)
                .Take(1)
                .ToArray();
            return new MediaRootAvailabilityProbe(
                MediaRootAvailabilityStatus.Accessible,
                MediaRootAvailabilityDiagnostic.NotChecked);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (UnauthorizedAccessException)
        {
            return new MediaRootAvailabilityProbe(
                MediaRootAvailabilityStatus.Inaccessible,
                MediaRootAvailabilityDiagnostic.AccessDenied);
        }
        catch (IOException) when (absolutePath.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return new MediaRootAvailabilityProbe(
                MediaRootAvailabilityStatus.Inaccessible,
                MediaRootAvailabilityDiagnostic.NetworkUnavailable);
        }
        catch (IOException)
        {
            return new MediaRootAvailabilityProbe(
                MediaRootAvailabilityStatus.Inaccessible,
                MediaRootAvailabilityDiagnostic.RemovableUnavailable);
        }
        catch (Exception)
        {
            return new MediaRootAvailabilityProbe(
                MediaRootAvailabilityStatus.Unknown,
                MediaRootAvailabilityDiagnostic.Unknown);
        }
    }

    private static MediaRootAvailabilityProbe GetUnavailableProbe(string absolutePath)
    {
        if (absolutePath.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return new MediaRootAvailabilityProbe(
                MediaRootAvailabilityStatus.Inaccessible,
                MediaRootAvailabilityDiagnostic.NetworkUnavailable);
        }

        try
        {
            var root = Path.GetPathRoot(absolutePath);
            if (!string.IsNullOrEmpty(root))
            {
                var drive = new DriveInfo(root);
                if (drive.DriveType == DriveType.Removable)
                {
                    return new MediaRootAvailabilityProbe(
                        MediaRootAvailabilityStatus.Inaccessible,
                        MediaRootAvailabilityDiagnostic.RemovableUnavailable);
                }
            }
        }
        catch
        {
            // Unknown is safer than claiming a reliable absence.
        }

        return new MediaRootAvailabilityProbe(
            MediaRootAvailabilityStatus.Inaccessible,
            MediaRootAvailabilityDiagnostic.PathMissing);
    }

    private static MediaRootAvailabilityProbe GetTimeoutProbe(string absolutePath)
    {
        var diagnostic = absolutePath.StartsWith(@"\\", StringComparison.Ordinal)
            ? MediaRootAvailabilityDiagnostic.NetworkUnavailable
            : MediaRootAvailabilityDiagnostic.Unknown;
        return new MediaRootAvailabilityProbe(
            MediaRootAvailabilityStatus.Inaccessible,
            diagnostic);
    }

    private static MediaRootAvailabilityProbe GetBusyProbe(string absolutePath)
    {
        var diagnostic = absolutePath.StartsWith(@"\\", StringComparison.Ordinal)
            ? MediaRootAvailabilityDiagnostic.NetworkUnavailable
            : MediaRootAvailabilityDiagnostic.Unknown;
        return new MediaRootAvailabilityProbe(
            MediaRootAvailabilityStatus.Inaccessible,
            diagnostic);
    }

    private static string NormalizeProbeKey(string absolutePath)
    {
        return absolutePath
            .Normalize(NormalizationForm.FormC)
            .TrimEnd('\\')
            .ToUpperInvariant();
    }

    private static string RebuildCanonicalPath(
        string original,
        IReadOnlyList<string> components)
    {
        if (original.Length >= 2
            && char.IsLetter(original[0])
            && original[1] == ':')
        {
            var suffix = string.Join('\\', components.Skip(1));
            return string.IsNullOrEmpty(suffix)
                ? char.ToUpperInvariant(original[0]) + ":\\"
                : char.ToUpperInvariant(original[0]) + ":\\" + suffix;
        }

        var rebuilt = @"\\" + string.Join("\\", components);
        if (rebuilt.Length > 2 && original.EndsWith('\\'))
        {
            rebuilt += "\\";
        }
        return rebuilt;
    }
}
