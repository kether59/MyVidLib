using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;

namespace MyVidLib.Infrastructure.Persistence;

public sealed class EfMediaIdentificationRepository : IMediaIdentificationRepository
{
    private readonly MyVidLibDbContext _context;
    private readonly TimeProvider _timeProvider;

    public EfMediaIdentificationRepository(
        MyVidLibDbContext context,
        TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<MediaFileIdentificationInputDto>> GetFilesNeedingAnalysisAsync(
        int count,
        CancellationToken cancellationToken)
    {
        return await _context.MediaFiles
            .AsNoTracking()
            .Where(file =>
                !_context.MediaIdentificationProposals
                    .Any(proposal => proposal.MediaFileId == file.Id)
                || _context.MediaIdentificationProposals.Any(proposal =>
                    proposal.MediaFileId == file.Id
                    && proposal.ParserVersion != LocalMediaNameParser.Version
                    && !proposal.IsManuallyEdited
                    && proposal.Status != MediaIdentificationStatus.Accepted
                    && proposal.Status != MediaIdentificationStatus.Rejected))
            .OrderBy(file => file.Id)
            .Take(count)
            .Select(file => new MediaFileIdentificationInputDto(
                file.Id,
                file.Name,
                file.RelativePath))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<MediaIdentificationProposalDto>> GetReviewQueueAsync(
        int count,
        CancellationToken cancellationToken)
    {
        var proposals = await _context.MediaIdentificationProposals
            .AsNoTracking()
            .Include(proposal => proposal.MediaFile)
                .ThenInclude(file => file!.MediaRoot)
            .Where(proposal =>
                proposal.Status != MediaIdentificationStatus.Accepted
                && proposal.Status != MediaIdentificationStatus.Rejected)
            .OrderBy(proposal => proposal.Status == MediaIdentificationStatus.NeedsReview ? 0 : 1)
            .ThenBy(proposal => proposal.CreatedAt)
            .Take(count)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        return proposals
            .Where(proposal => proposal.MediaFile is not null)
            .Select(ToDto)
            .ToArray();
    }

    public async Task<IReadOnlyList<MediaWorkOptionDto>> GetWorkOptionsAsync(
        CancellationToken cancellationToken)
    {
        var works = await _context.MediaWorks
            .AsNoTracking()
            .Where(work => !work.IsArchived && work.WorkType != WorkType.Series)
            .OrderBy(work => work.Title)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        var assignedWorkIds = await _context.MediaFileAssignments
            .AsNoTracking()
            .Where(assignment =>
                !assignment.IsArchived && assignment.Role == AssignmentRole.Primary)
            .Select(assignment => assignment.MediaWorkId)
            .Distinct()
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        var assigned = assignedWorkIds.ToHashSet();

        return works
            .Select(work => new MediaWorkOptionDto(
                work.Id,
                work.Title ?? "(untitled)",
                work.WorkType,
                assigned.Contains(work.Id)))
            .ToArray();
    }

    public async Task<IReadOnlyList<MediaWorkOptionDto>> GetSeriesOptionsAsync(
        CancellationToken cancellationToken)
    {
        return await _context.MediaWorks
            .AsNoTracking()
            .Where(work => !work.IsArchived && work.WorkType == WorkType.Series)
            .OrderBy(work => work.Title)
            .Select(work => new MediaWorkOptionDto(
                work.Id,
                work.Title ?? "(untitled)",
                work.WorkType,
                false))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<MediaIdentificationProposal?> GetProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken) =>
        _context.MediaIdentificationProposals
            .SingleOrDefaultAsync(proposal => proposal.Id == proposalId, cancellationToken);

    public async Task AddOrUpdateProposalsAsync(
        IReadOnlyList<MediaIdentificationProposal> proposals,
        CancellationToken cancellationToken)
    {
        var fileIds = proposals.Select(proposal => proposal.MediaFileId).ToArray();
        var existingByFileId = await _context.MediaIdentificationProposals
            .Where(proposal => fileIds.Contains(proposal.MediaFileId))
            .ToDictionaryAsync(proposal => proposal.MediaFileId, cancellationToken)
            .ConfigureAwait(false);

        foreach (var incoming in proposals)
        {
            if (!existingByFileId.TryGetValue(incoming.MediaFileId, out var existing))
            {
                _context.MediaIdentificationProposals.Add(incoming);
                continue;
            }

            if (existing.IsManuallyEdited
                || existing.Status is MediaIdentificationStatus.Accepted
                    or MediaIdentificationStatus.Rejected)
            {
                continue;
            }

            CopyParsedValues(incoming, existing);
        }

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveProposalAsync(
        MediaIdentificationProposal proposal,
        CancellationToken cancellationToken)
    {
        proposal.LastAnalyzedAt = _timeProvider.GetUtcNow().UtcDateTime;
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RejectProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken)
    {
        var proposal = await GetProposalAsync(proposalId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new MediaIdentificationNotFoundException(proposalId);
        EnsureOpen(proposal);
        proposal.Status = MediaIdentificationStatus.Rejected;
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task AssociateWithExistingWorkAsync(
        Guid proposalId,
        Guid mediaWorkId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        var proposal = await GetProposalAsync(proposalId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new MediaIdentificationNotFoundException(proposalId);
        var work = await _context.MediaWorks
            .SingleOrDefaultAsync(item => item.Id == mediaWorkId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new MediaIdentificationConflictException("The selected work no longer exists.");

        EnsureOpen(proposal);
        if (work.IsArchived)
        {
            throw new MediaIdentificationConflictException(
                "The selected work is archived.");
        }

        EnsureCompatibleType(proposal, work.WorkType);
        await EnsureCanBecomePrimaryAsync(proposal, work.Id, cancellationToken)
            .ConfigureAwait(false);
        CompleteAssociation(proposal, work.Id);

        await _context.MediaFileAssignments.AddAsync(
            CreateAssignment(proposal.MediaFileId, work.Id),
            cancellationToken).ConfigureAwait(false);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task CreateMovieAndAssociateAsync(
        Guid proposalId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        var proposal = await GetProposalAsync(proposalId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new MediaIdentificationNotFoundException(proposalId);
        EnsureOpen(proposal);
        EnsureCompatibleType(proposal, WorkType.Movie);
        await EnsureFileIsUnassignedAsync(proposal, cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(proposal.SuggestedTitle))
        {
            throw new MediaIdentificationValidationException(
                "Correct the proposed title before creating a movie.");
        }

        var movie = new Movie
        {
            Id = Guid.NewGuid(),
            WorkType = WorkType.Movie,
            Title = proposal.SuggestedTitle.Trim(),
            ReleaseYear = proposal.SuggestedReleaseYear,
            CatalogueStatus = CatalogueStatus.Unknown,
            CreatedAt = _timeProvider.GetUtcNow().UtcDateTime
        };
        _context.MediaWorks.Add(movie);
        CompleteAssociation(proposal, movie.Id);
        await _context.MediaFileAssignments.AddAsync(
            CreateAssignment(proposal.MediaFileId, movie.Id),
            cancellationToken).ConfigureAwait(false);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task CreateEpisodeAndAssociateAsync(
        Guid proposalId,
        NewEpisodeResolutionDto resolution,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        var proposal = await GetProposalAsync(proposalId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new MediaIdentificationNotFoundException(proposalId);
        EnsureOpen(proposal);
        EnsureCompatibleType(proposal, WorkType.Episode);
        await EnsureFileIsUnassignedAsync(proposal, cancellationToken).ConfigureAwait(false);
        ValidateSeason(resolution.SeasonKind, resolution.SeasonNumber);

        MediaWork series;
        if (resolution.SeriesWorkId is Guid seriesId)
        {
            series = await _context.MediaWorks
                .SingleOrDefaultAsync(work => work.Id == seriesId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new MediaIdentificationConflictException("The selected series no longer exists.");
            if (series.WorkType != WorkType.Series || series.IsArchived)
            {
                throw new MediaIdentificationValidationException(
                    "The selected parent work is not an active series.");
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(resolution.NewSeriesTitle))
            {
                throw new MediaIdentificationValidationException(
                    "A new series title is required.");
            }

            series = new Series
            {
                Id = Guid.NewGuid(),
                WorkType = WorkType.Series,
                Title = resolution.NewSeriesTitle.Trim(),
                CatalogueStatus = CatalogueStatus.Unknown,
                CreatedAt = _timeProvider.GetUtcNow().UtcDateTime
            };
            _context.MediaWorks.Add(series);
        }

        var season = await _context.Seasons.SingleOrDefaultAsync(
                item => item.SeriesWorkId == series.Id
                    && item.SeasonKind == resolution.SeasonKind
                    && item.SeasonNumber == resolution.SeasonNumber,
                cancellationToken)
            .ConfigureAwait(false);
        if (season is null)
        {
            var lastSortOrder = await _context.Seasons
                .Where(item => item.SeriesWorkId == series.Id)
                .Select(item => (int?)item.SortOrder)
                .MaxAsync(cancellationToken)
                .ConfigureAwait(false);
            season = new Season
            {
                Id = Guid.NewGuid(),
                SeriesWorkId = series.Id,
                SeasonKind = resolution.SeasonKind,
                SeasonNumber = resolution.SeasonNumber,
                SortOrder = (lastSortOrder ?? -1) + 1,
                Title = GetSeasonTitle(resolution.SeasonKind, resolution.SeasonNumber),
                CreatedAt = _timeProvider.GetUtcNow().UtcDateTime
            };
            _context.Seasons.Add(season);
        }

        if (resolution.EpisodeNumber is int episodeNumber
            && await _context.MediaWorks.OfType<Episode>().AnyAsync(
                episode => episode.SeasonId == season.Id
                    && episode.InternalEpisodeNumber == episodeNumber,
                cancellationToken).ConfigureAwait(false))
        {
            throw new MediaIdentificationConflictException(
                "An episode with this number already exists in the selected season.");
        }

        var newEpisode = new Episode
        {
            Id = Guid.NewGuid(),
            WorkType = WorkType.Episode,
            SeriesWorkId = series.Id,
            SeasonId = season.Id,
            InternalEpisodeNumber = resolution.EpisodeNumber,
            EpisodeType = resolution.EpisodeType,
            Title = resolution.Title.Trim(),
            CatalogueStatus = CatalogueStatus.Unknown,
            CreatedAt = _timeProvider.GetUtcNow().UtcDateTime
        };
        _context.MediaWorks.Add(newEpisode);
        CompleteAssociation(proposal, newEpisode.Id);
        await _context.MediaFileAssignments.AddAsync(
            CreateAssignment(proposal.MediaFileId, newEpisode.Id),
            cancellationToken).ConfigureAwait(false);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureCanBecomePrimaryAsync(
        MediaIdentificationProposal proposal,
        Guid workId,
        CancellationToken cancellationToken)
    {
        await EnsureFileIsUnassignedAsync(proposal, cancellationToken).ConfigureAwait(false);
        var workHasPrimary = await _context.MediaFileAssignments.AnyAsync(
            assignment => assignment.MediaWorkId == workId
                && assignment.Role == AssignmentRole.Primary
                && !assignment.IsArchived,
            cancellationToken).ConfigureAwait(false);
        if (workHasPrimary)
        {
            throw new MediaIdentificationConflictException(
                "The work already has a primary file. Duplicate management is outside this milestone.");
        }
    }

    private async Task EnsureFileIsUnassignedAsync(
        MediaIdentificationProposal proposal,
        CancellationToken cancellationToken)
    {
        var fileAlreadyAssigned = await _context.MediaFileAssignments.AnyAsync(
            assignment => assignment.MediaFileId == proposal.MediaFileId
                && assignment.Role == AssignmentRole.Primary
                && !assignment.IsArchived,
            cancellationToken).ConfigureAwait(false);
        var fileIsConfirmedDuplicate = await _context.MediaFileDuplicates.AnyAsync(
            duplicate => duplicate.DuplicateMediaFileId == proposal.MediaFileId
                && duplicate.MatchStatus == MatchStatus.Confirmed
                && !duplicate.IsArchived,
            cancellationToken).ConfigureAwait(false);
        if (fileAlreadyAssigned || fileIsConfirmedDuplicate)
        {
            throw new MediaIdentificationConflictException(
                "The file already has an active logical assignment.");
        }
    }

    private static void EnsureOpen(MediaIdentificationProposal proposal)
    {
        if (proposal.Status is MediaIdentificationStatus.Accepted
            or MediaIdentificationStatus.Rejected
            || proposal.ResolvedMediaWorkId is not null)
        {
            throw new MediaIdentificationConflictException(
                "The proposal has already been resolved.");
        }
    }

    private static void EnsureCompatibleType(
        MediaIdentificationProposal proposal,
        WorkType selectedType)
    {
        if (selectedType == WorkType.Series)
        {
            throw new MediaIdentificationValidationException(
                "A series is a container and cannot be associated directly with a video file.");
        }

        if (proposal.SuggestedWorkType is WorkType suggestedType
            && suggestedType != selectedType)
        {
            throw new MediaIdentificationValidationException(
                "Correct the proposed work type before resolving it.");
        }
    }

    private void CompleteAssociation(
        MediaIdentificationProposal proposal,
        Guid workId)
    {
        proposal.Status = MediaIdentificationStatus.Accepted;
        proposal.ResolvedMediaWorkId = workId;
        proposal.LastAnalyzedAt = _timeProvider.GetUtcNow().UtcDateTime;
    }

    private MediaFileAssignment CreateAssignment(Guid fileId, Guid workId) =>
        new()
        {
            Id = Guid.NewGuid(),
            MediaFileId = fileId,
            MediaWorkId = workId,
            Role = AssignmentRole.Primary,
            MatchStatus = MatchStatus.Manual,
            AssociatedAt = _timeProvider.GetUtcNow().UtcDateTime
        };

    private static void ValidateSeason(SeasonKind kind, int? number)
    {
        var valid = kind switch
        {
            SeasonKind.Normal => number is > 0,
            SeasonKind.Special => number == 0,
            SeasonKind.Unknown => number is null,
            _ => false
        };
        if (!valid)
        {
            throw new MediaIdentificationValidationException(
                "Season kind and number do not satisfy the season rules.");
        }
    }

    private static string GetSeasonTitle(SeasonKind kind, int? number) =>
        kind switch
        {
            SeasonKind.Normal => $"Season {number}",
            SeasonKind.Special => "Specials",
            SeasonKind.Unknown => "Unknown season",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

    private static void CopyParsedValues(
        MediaIdentificationProposal source,
        MediaIdentificationProposal destination)
    {
        destination.SuggestedTitle = source.SuggestedTitle;
        destination.SuggestedReleaseYear = source.SuggestedReleaseYear;
        destination.SuggestedWorkType = source.SuggestedWorkType;
        destination.SuggestedSeriesTitle = source.SuggestedSeriesTitle;
        destination.SuggestedSeasonNumber = source.SuggestedSeasonNumber;
        destination.SuggestedSeasonKind = source.SuggestedSeasonKind;
        destination.SuggestedEpisodeNumber = source.SuggestedEpisodeNumber;
        destination.SuggestedEpisodeType = source.SuggestedEpisodeType;
        destination.EvidenceJson = source.EvidenceJson;
        destination.AmbiguousFieldsJson = source.AmbiguousFieldsJson;
        destination.Status = source.Status;
        destination.ParserVersion = source.ParserVersion;
        destination.LastAnalyzedAt = source.LastAnalyzedAt;
    }

    private static MediaIdentificationProposalDto ToDto(
        MediaIdentificationProposal proposal)
    {
        var file = proposal.MediaFile
            ?? throw new InvalidOperationException(
                "An identification proposal has no physical file.");

        return new MediaIdentificationProposalDto(
            proposal.Id,
            proposal.MediaFileId,
            file.MediaRoot?.Name,
            file.Name,
            file.RelativePath,
            file.SizeBytes,
            file.AvailabilityStatus,
            proposal.SuggestedTitle,
            proposal.SuggestedReleaseYear,
            proposal.SuggestedWorkType,
            proposal.SuggestedSeriesTitle,
            proposal.SuggestedSeasonNumber,
            proposal.SuggestedSeasonKind,
            proposal.SuggestedEpisodeNumber,
            proposal.SuggestedEpisodeType,
            DeserializeList(proposal.EvidenceJson),
            DeserializeList(proposal.AmbiguousFieldsJson),
            proposal.Status,
            proposal.ParserVersion,
            proposal.IsManuallyEdited,
            proposal.CreatedAt,
            proposal.LastAnalyzedAt,
            proposal.ResolvedMediaWorkId);
    }

    private static IReadOnlyList<string> DeserializeList(string json) =>
        JsonSerializer.Deserialize<string[]>(json)
        ?? throw new InvalidOperationException("Stored identification details are invalid.");
}
