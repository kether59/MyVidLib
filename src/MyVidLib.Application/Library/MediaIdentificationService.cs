using System.Text.Json;
using MyVidLib.Domain.Media;

namespace MyVidLib.Application.Library;

public sealed class MediaIdentificationService
{
    private const int MaximumBatchSize = 1000;
    private readonly IMediaIdentificationRepository _repository;
    private readonly TimeProvider _timeProvider;

    public MediaIdentificationService(
        IMediaIdentificationRepository repository,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public Task<IReadOnlyList<MediaIdentificationProposalDto>> GetReviewQueueAsync(
        int count,
        CancellationToken cancellationToken)
    {
        ValidateCount(count);
        return _repository.GetReviewQueueAsync(count, cancellationToken);
    }

    public Task<IReadOnlyList<MediaWorkOptionDto>> GetWorkOptionsAsync(
        CancellationToken cancellationToken) =>
        _repository.GetWorkOptionsAsync(cancellationToken);

    public Task<IReadOnlyList<MediaWorkOptionDto>> GetSeriesOptionsAsync(
        CancellationToken cancellationToken) =>
        _repository.GetSeriesOptionsAsync(cancellationToken);

    public async Task<int> AnalyzeNewFilesAsync(
        int count,
        CancellationToken cancellationToken)
    {
        ValidateCount(count);
        var files = await _repository
            .GetFilesWithoutProposalsAsync(count, cancellationToken)
            .ConfigureAwait(false);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var proposals = files.Select(file =>
        {
            var result = LocalMediaNameParser.Parse(file.Name, file.RelativePath);
            return ToEntity(file.MediaFileId, result, now);
        }).ToArray();

        await _repository.AddOrUpdateProposalsAsync(proposals, cancellationToken)
            .ConfigureAwait(false);
        return proposals.Length;
    }

    public async Task UpdateProposalAsync(
        Guid proposalId,
        MediaIdentificationEditDto edit,
        CancellationToken cancellationToken)
    {
        ValidateEdit(edit);
        var proposal = await GetEditableProposalAsync(proposalId, cancellationToken)
            .ConfigureAwait(false);

        proposal.SuggestedTitle = NormalizeOptional(edit.Title);
        proposal.SuggestedReleaseYear = edit.ReleaseYear;
        proposal.SuggestedWorkType = edit.WorkType;
        proposal.SuggestedSeriesTitle = NormalizeOptional(edit.SeriesTitle);
        proposal.SuggestedSeasonNumber = edit.SeasonNumber;
        proposal.SuggestedSeasonKind = edit.SeasonKind;
        proposal.SuggestedEpisodeNumber = edit.EpisodeNumber;
        proposal.SuggestedEpisodeType = edit.EpisodeType;
        proposal.AmbiguousFieldsJson = "[]";
        proposal.IsManuallyEdited = true;
        proposal.Status = MediaIdentificationStatus.NeedsReview;

        await _repository.SaveProposalAsync(proposal, cancellationToken).ConfigureAwait(false);
    }

    public Task RejectProposalAsync(Guid proposalId, CancellationToken cancellationToken) =>
        _repository.RejectProposalAsync(proposalId, cancellationToken);

    public Task AssociateWithExistingWorkAsync(
        Guid proposalId,
        Guid mediaWorkId,
        CancellationToken cancellationToken) =>
        _repository.AssociateWithExistingWorkAsync(
            proposalId,
            mediaWorkId,
            cancellationToken);

    public Task CreateMovieAndAssociateAsync(
        Guid proposalId,
        CancellationToken cancellationToken) =>
        _repository.CreateMovieAndAssociateAsync(proposalId, cancellationToken);

    public Task CreateEpisodeAndAssociateAsync(
        Guid proposalId,
        NewEpisodeResolutionDto resolution,
        CancellationToken cancellationToken)
    {
        ValidateEpisodeResolution(resolution);
        return _repository.CreateEpisodeAndAssociateAsync(
            proposalId,
            resolution,
            cancellationToken);
    }

    private async Task<MediaIdentificationProposal> GetEditableProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken)
    {
        var proposal = await _repository.GetProposalAsync(proposalId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new MediaIdentificationNotFoundException(proposalId);

        if (proposal.Status is MediaIdentificationStatus.Accepted
            or MediaIdentificationStatus.Rejected)
        {
            throw new MediaIdentificationConflictException(
                "A resolved proposal cannot be edited.");
        }

        return proposal;
    }

    private static MediaIdentificationProposal ToEntity(
        Guid mediaFileId,
        LocalMediaIdentificationResult result,
        DateTime analyzedAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            MediaFileId = mediaFileId,
            SuggestedTitle = result.SuggestedTitle,
            SuggestedReleaseYear = result.SuggestedReleaseYear,
            SuggestedWorkType = result.SuggestedWorkType,
            SuggestedSeriesTitle = result.SuggestedSeriesTitle,
            SuggestedSeasonNumber = result.SuggestedSeasonNumber,
            SuggestedSeasonKind = result.SuggestedSeasonKind,
            SuggestedEpisodeNumber = result.SuggestedEpisodeNumber,
            SuggestedEpisodeType = result.SuggestedEpisodeType,
            EvidenceJson = JsonSerializer.Serialize(result.Evidence),
            AmbiguousFieldsJson = JsonSerializer.Serialize(result.AmbiguousFields),
            Status = result.Status,
            ParserVersion = LocalMediaNameParser.Version,
            CreatedAt = analyzedAt,
            LastAnalyzedAt = analyzedAt
        };

    private static void ValidateCount(int count)
    {
        if (count is < 1 or > MaximumBatchSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(count),
                $"The identification batch size must be between 1 and {MaximumBatchSize}.");
        }
    }

    private static void ValidateEdit(MediaIdentificationEditDto edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (string.IsNullOrWhiteSpace(edit.Title))
        {
            throw new MediaIdentificationValidationException("A title is required.");
        }

        if (edit.ReleaseYear is <= 0
            || edit.SeasonNumber is < 0
            || edit.EpisodeNumber is <= 0)
        {
            throw new MediaIdentificationValidationException(
                "Year, season and episode numbers must be valid positive values.");
        }

        if (edit.WorkType is WorkType.Series
            || edit.WorkType is not null && !Enum.IsDefined(edit.WorkType.Value))
        {
            throw new MediaIdentificationValidationException(
                "A video file can only be identified as a movie or an episode.");
        }

        if (edit.EpisodeType is not null && !Enum.IsDefined(edit.EpisodeType.Value))
        {
            throw new MediaIdentificationValidationException("Episode type is invalid.");
        }

        ValidateSeason(edit.SeasonKind, edit.SeasonNumber);

        var hasEpisodeDetails = edit.SeriesTitle is not null
            || edit.SeasonKind is not null
            || edit.SeasonNumber is not null
            || edit.EpisodeNumber is not null
            || edit.EpisodeType is not null;
        if (edit.WorkType == WorkType.Movie && hasEpisodeDetails)
        {
            throw new MediaIdentificationValidationException(
                "A movie cannot have series, season or episode details.");
        }

        if (edit.WorkType == WorkType.Episode)
        {
            if (edit.ReleaseYear is not null)
            {
                throw new MediaIdentificationValidationException(
                    "An episode cannot have a release year.");
            }

            if (edit.SeasonKind is null || edit.EpisodeType is null)
            {
                throw new MediaIdentificationValidationException(
                    "An episode requires a season kind and episode type.");
            }
        }

        if (edit.WorkType is not WorkType.Episode
            && (edit.SeasonKind is not null || edit.SeasonNumber is not null
                || edit.EpisodeType is not null))
        {
            throw new MediaIdentificationValidationException(
                "Season and episode details require the Episode work type.");
        }
    }

    private static void ValidateEpisodeResolution(NewEpisodeResolutionDto resolution)
    {
        ArgumentNullException.ThrowIfNull(resolution);
        if (string.IsNullOrWhiteSpace(resolution.Title))
        {
            throw new MediaIdentificationValidationException("An episode title is required.");
        }

        if (resolution.SeriesWorkId is null && string.IsNullOrWhiteSpace(resolution.NewSeriesTitle))
        {
            throw new MediaIdentificationValidationException(
                "Select an existing series or provide a new series title.");
        }

        if (resolution.SeriesWorkId is not null && !string.IsNullOrWhiteSpace(resolution.NewSeriesTitle))
        {
            throw new MediaIdentificationValidationException(
                "Choose either an existing series or a new series title.");
        }

        if (resolution.EpisodeNumber is <= 0)
        {
            throw new MediaIdentificationValidationException(
                "Episode number must be positive when provided.");
        }

        if (!Enum.IsDefined(resolution.EpisodeType))
        {
            throw new MediaIdentificationValidationException("Episode type is invalid.");
        }

        ValidateSeason(resolution.SeasonKind, resolution.SeasonNumber);
    }

    private static void ValidateSeason(SeasonKind? seasonKind, int? seasonNumber)
    {
        var valid = seasonKind switch
        {
            null => seasonNumber is null,
            SeasonKind.Normal => seasonNumber is > 0,
            SeasonKind.Special => seasonNumber == 0,
            SeasonKind.Unknown => seasonNumber is null,
            _ => false
        };

        if (!valid)
        {
            throw new MediaIdentificationValidationException(
                "Season kind and season number are inconsistent.");
        }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
