using System.Text;
using MyVidLib.Domain.Media;

namespace MyVidLib.Application.Library;

public sealed class MediaRootService
{
    private static readonly SemaphoreSlim MutationLock = new(1, 1);
    private readonly IMediaRootRepository _repository;
    private readonly IMediaRootPathService _pathService;

    public MediaRootService(
        IMediaRootRepository repository,
        IMediaRootPathService pathService)
    {
        _repository = repository;
        _pathService = pathService;
    }

    public async Task<IReadOnlyList<MediaRootDto>> GetAllAsync(
        CancellationToken cancellationToken)
    {
        var mediaRoots = await _repository.GetAllAsync(cancellationToken).ConfigureAwait(false);
        return mediaRoots.Select(ToDto).ToArray();
    }

    public async Task<MediaRootDto> AddAsync(
        string name,
        string absolutePath,
        PathCaseMode pathCaseMode,
        CancellationToken cancellationToken)
    {
        await MutationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ValidateName(name);
            var normalizedPath = await _pathService
                .NormalizeAndValidateAsync(absolutePath, cancellationToken)
                .ConfigureAwait(false);

            await EnsureUniquePathAsync(normalizedPath, pathCaseMode, null, cancellationToken)
                .ConfigureAwait(false);

            var probe = await _pathService
                .CheckAvailabilityAsync(normalizedPath, cancellationToken)
                .ConfigureAwait(false);
            var now = DateTime.UtcNow;
            var mediaRoot = new MediaRoot
            {
                Id = Guid.NewGuid(),
                Name = name.Trim(),
                AbsolutePath = normalizedPath,
                NormalizedAbsolutePath = NormalizeForComparison(normalizedPath, pathCaseMode),
                AvailabilityStatus = probe.Status,
                AvailabilityDiagnostic = probe.Diagnostic,
                PathCaseMode = pathCaseMode,
                CreatedAt = now,
                ModifiedAt = now
            };

            await _repository.AddAsync(mediaRoot, cancellationToken).ConfigureAwait(false);
            return ToDto(mediaRoot);
        }
        finally
        {
            MutationLock.Release();
        }
    }

    public async Task<MediaRootDto> UpdateAsync(
        Guid id,
        string name,
        string absolutePath,
        PathCaseMode pathCaseMode,
        CancellationToken cancellationToken)
    {
        await MutationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ValidateName(name);
            var mediaRoot = await _repository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
                ?? throw new MediaRootNotFoundException(id);
            var normalizedPath = await _pathService
                .NormalizeAndValidateAsync(absolutePath, cancellationToken)
                .ConfigureAwait(false);

            await EnsureUniquePathAsync(normalizedPath, pathCaseMode, id, cancellationToken)
                .ConfigureAwait(false);

            var probe = await _pathService
                .CheckAvailabilityAsync(normalizedPath, cancellationToken)
                .ConfigureAwait(false);
            mediaRoot.Name = name.Trim();
            mediaRoot.AbsolutePath = normalizedPath;
            mediaRoot.NormalizedAbsolutePath =
                NormalizeForComparison(normalizedPath, pathCaseMode);
            mediaRoot.PathCaseMode = pathCaseMode;
            mediaRoot.AvailabilityStatus = probe.Status;
            mediaRoot.AvailabilityDiagnostic = probe.Diagnostic;
            mediaRoot.ModifiedAt = DateTime.UtcNow;

            await _repository.UpdateAsync(mediaRoot, cancellationToken).ConfigureAwait(false);
            return ToDto(mediaRoot);
        }
        finally
        {
            MutationLock.Release();
        }
    }

    public async Task<MediaRootDto> SetEnabledAsync(
        Guid id,
        bool isEnabled,
        CancellationToken cancellationToken)
    {
        var mediaRoot = await _repository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new MediaRootNotFoundException(id);

        if (!isEnabled)
        {
            mediaRoot.AvailabilityStatus = MediaRootAvailabilityStatus.Disabled;
            mediaRoot.AvailabilityDiagnostic = MediaRootAvailabilityDiagnostic.NotChecked;
        }
        else
        {
            var probe = await _pathService
                .CheckAvailabilityAsync(mediaRoot.AbsolutePath, cancellationToken)
                .ConfigureAwait(false);
            mediaRoot.AvailabilityStatus = probe.Status;
            mediaRoot.AvailabilityDiagnostic = probe.Diagnostic;
        }

        mediaRoot.ModifiedAt = DateTime.UtcNow;
        await _repository.UpdateAsync(mediaRoot, cancellationToken).ConfigureAwait(false);
        return ToDto(mediaRoot);
    }

    public async Task<MediaRootDto> RefreshAvailabilityAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var mediaRoot = await _repository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new MediaRootNotFoundException(id);

        if (mediaRoot.AvailabilityStatus == MediaRootAvailabilityStatus.Disabled)
        {
            return ToDto(mediaRoot);
        }

        var probe = await _pathService
            .CheckAvailabilityAsync(mediaRoot.AbsolutePath, cancellationToken)
            .ConfigureAwait(false);
        mediaRoot.AvailabilityStatus = probe.Status;
        mediaRoot.AvailabilityDiagnostic = probe.Diagnostic;
        mediaRoot.ModifiedAt = DateTime.UtcNow;
        await _repository.UpdateAsync(mediaRoot, cancellationToken).ConfigureAwait(false);
        return ToDto(mediaRoot);
    }

    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        var mediaRoot = await _repository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new MediaRootNotFoundException(id);
        await _repository.RemoveAsync(mediaRoot, cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureUniquePathAsync(
        string normalizedPath,
        PathCaseMode pathCaseMode,
        Guid? excludedId,
        CancellationToken cancellationToken)
    {
        var mediaRoots = await _repository.GetAllAsync(cancellationToken).ConfigureAwait(false);
        foreach (var mediaRoot in mediaRoots)
        {
            if (mediaRoot.Id == excludedId)
            {
                continue;
            }

            var duplicate = pathCaseMode == PathCaseMode.Insensitive
                || mediaRoot.PathCaseMode == PathCaseMode.Insensitive
                    ? string.Equals(
                        normalizedPath,
                        mediaRoot.AbsolutePath,
                        StringComparison.OrdinalIgnoreCase)
                    : string.Equals(
                        normalizedPath,
                        mediaRoot.AbsolutePath,
                        StringComparison.Ordinal);

            if (duplicate)
            {
                throw new MediaRootDuplicateException(
                    "A source with this absolute path already exists.");
            }
        }
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new MediaRootValidationException("The source name is required.");
        }

        if (name.Trim().Length > 200)
        {
            throw new MediaRootValidationException(
                "The source name cannot exceed 200 characters.");
        }
    }

    private static string NormalizeForComparison(
        string absolutePath,
        PathCaseMode pathCaseMode)
    {
        var normalized = absolutePath.Normalize(NormalizationForm.FormC);
        return pathCaseMode == PathCaseMode.Insensitive
            ? normalized.ToUpperInvariant()
            : normalized;
    }

    private static MediaRootDto ToDto(MediaRoot mediaRoot) => new(
        mediaRoot.Id,
        mediaRoot.Name,
        mediaRoot.AbsolutePath,
        mediaRoot.AvailabilityStatus,
        mediaRoot.PathCaseMode,
        mediaRoot.AvailabilityDiagnostic,
        mediaRoot.CreatedAt,
        mediaRoot.ModifiedAt);
}
