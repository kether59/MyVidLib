using MyVidLib.Domain.Media;

namespace MyVidLib.Application.Library;

public interface IMediaIdentificationRepository
{
    Task<IReadOnlyList<MediaFileIdentificationInputDto>> GetFilesWithoutProposalsAsync(
        int count,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MediaIdentificationProposalDto>> GetReviewQueueAsync(
        int count,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MediaWorkOptionDto>> GetWorkOptionsAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<MediaWorkOptionDto>> GetSeriesOptionsAsync(
        CancellationToken cancellationToken);

    Task<MediaIdentificationProposal?> GetProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken);

    Task AddOrUpdateProposalsAsync(
        IReadOnlyList<MediaIdentificationProposal> proposals,
        CancellationToken cancellationToken);

    Task SaveProposalAsync(
        MediaIdentificationProposal proposal,
        CancellationToken cancellationToken);

    Task RejectProposalAsync(
        Guid proposalId,
        CancellationToken cancellationToken);

    Task AssociateWithExistingWorkAsync(
        Guid proposalId,
        Guid mediaWorkId,
        CancellationToken cancellationToken);

    Task CreateMovieAndAssociateAsync(
        Guid proposalId,
        CancellationToken cancellationToken);

    Task CreateEpisodeAndAssociateAsync(
        Guid proposalId,
        NewEpisodeResolutionDto resolution,
        CancellationToken cancellationToken);
}
