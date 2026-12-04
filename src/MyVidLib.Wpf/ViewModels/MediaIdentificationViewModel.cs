using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;

namespace MyVidLib.Wpf.ViewModels;

public partial class MediaIdentificationViewModel : ObservableObject
{
    private readonly MediaIdentificationService _service;
    private readonly ILogger<MediaIdentificationViewModel> _logger;

    [ObservableProperty]
    private ObservableCollection<MediaIdentificationProposalDto> _proposals = [];

    [ObservableProperty]
    private ObservableCollection<MediaWorkOptionDto> _works = [];

    [ObservableProperty]
    private ObservableCollection<MediaWorkOptionDto> _series = [];

    [ObservableProperty]
    private MediaIdentificationProposalDto? _selectedProposal;

    [ObservableProperty]
    private Guid? _selectedWorkId;

    [ObservableProperty]
    private bool _selectedWorkHasActivePrimary;

    [ObservableProperty]
    private Guid? _selectedSeriesId;

    [ObservableProperty]
    private string _titleText = string.Empty;

    [ObservableProperty]
    private string _seriesTitleText = string.Empty;

    [ObservableProperty]
    private int? _releaseYear;

    [ObservableProperty]
    private WorkType? _selectedWorkType;

    [ObservableProperty]
    private int? _seasonNumber;

    [ObservableProperty]
    private SeasonKind? _selectedSeasonKind;

    [ObservableProperty]
    private int? _episodeNumber;

    [ObservableProperty]
    private EpisodeType? _selectedEpisodeType;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusMessage = "Load pending identification proposals.";

    [ObservableProperty]
    private string _warningMessage = string.Empty;

    [ObservableProperty]
    private string _ambiguitySummary = string.Empty;

    public IReadOnlyList<WorkType> WorkTypes { get; } = [WorkType.Movie, WorkType.Episode];
    public IReadOnlyList<SeasonKind> SeasonKinds { get; } =
        [SeasonKind.Normal, SeasonKind.Special, SeasonKind.Unknown];
    public IReadOnlyList<EpisodeType> EpisodeTypes { get; } =
        [EpisodeType.Standard, EpisodeType.Special, EpisodeType.OAV, EpisodeType.ONA, EpisodeType.Other];

    public MediaIdentificationViewModel(
        MediaIdentificationService service,
        ILogger<MediaIdentificationViewModel> logger)
    {
        _service = service;
        _logger = logger;
    }

    partial void OnSelectedProposalChanged(MediaIdentificationProposalDto? value)
    {
        if (value is null)
        {
            AmbiguitySummary = string.Empty;
            ResetEditor();
            return;
        }

        AmbiguitySummary = string.Join(
            ", ",
            value.AmbiguousFields.Select(DescribeAmbiguousField));
        TitleText = value.SuggestedTitle ?? string.Empty;
        SeriesTitleText = value.SuggestedSeriesTitle ?? string.Empty;
        ReleaseYear = value.SuggestedReleaseYear;
        SeasonNumber = value.SuggestedSeasonNumber;
        SelectedSeasonKind = value.SuggestedSeasonKind;
        EpisodeNumber = value.SuggestedEpisodeNumber;
        SelectedEpisodeType = value.SuggestedEpisodeType;
        SelectedWorkType = value.SuggestedWorkType;
        SelectedWorkId = null;
        SelectedSeriesId = null;
    }

    partial void OnSelectedWorkTypeChanged(WorkType? value)
    {
        if (value != WorkType.Movie)
        {
            return;
        }

        SeriesTitleText = string.Empty;
        SeasonNumber = null;
        SelectedSeasonKind = null;
        EpisodeNumber = null;
        SelectedEpisodeType = null;
        SelectedSeriesId = null;
    }

    partial void OnSelectedWorkIdChanged(Guid? value) =>
        UpdateSelectedWorkAvailability(value);

    partial void OnWorksChanged(ObservableCollection<MediaWorkOptionDto> value) =>
        UpdateSelectedWorkAvailability(SelectedWorkId);

    [RelayCommand]
    private Task RefreshAsync(CancellationToken cancellationToken) =>
        ExecuteAsync(
            async () =>
            {
                var previousId = SelectedProposal?.Id;
                await RefreshCoreAsync(cancellationToken).ConfigureAwait(true);
                SelectedProposal = previousId is Guid id
                    ? Proposals.FirstOrDefault(proposal => proposal.Id == id)
                    : Proposals.FirstOrDefault();
                StatusMessage = $"{Proposals.Count} pending proposal(s).";
            },
            "Unable to load identification proposals.",
            cancellationToken);

    [RelayCommand]
    private Task AnalyzeNewFilesAsync(CancellationToken cancellationToken) =>
        ExecuteAsync(
            async () =>
            {
                var analyzedCount = await _service
                    .AnalyzeNewFilesAsync(1000, cancellationToken)
                    .ConfigureAwait(true);
                await RefreshCoreAsync(cancellationToken).ConfigureAwait(true);
                StatusMessage = $"{analyzedCount} new or outdated proposal(s) analyzed.";
            },
            "Unable to analyze indexed files.",
            cancellationToken);

    [RelayCommand]
    private Task SaveCorrectionsAsync(CancellationToken cancellationToken) =>
        ExecuteAsync(
            async () =>
            {
                await SaveCorrectionsCoreAsync(cancellationToken).ConfigureAwait(true);
                StatusMessage = "Corrections saved. The proposal still requires an explicit decision.";
                await RefreshCoreAsync(cancellationToken).ConfigureAwait(true);
            },
            "Unable to save identification corrections.",
            cancellationToken);

    [RelayCommand]
    private Task AssociateWithExistingWorkAsync(CancellationToken cancellationToken) =>
        ExecuteAsync(
            async () =>
            {
                var proposal = RequireSelectedProposal();
                if (SelectedWorkId is not Guid workId)
                {
                    throw new MediaIdentificationValidationException(
                        "Select an existing movie or episode first.");
                }

                await _service.AssociateWithExistingWorkAsync(
                        proposal.Id,
                        workId,
                        cancellationToken)
                    .ConfigureAwait(true);
                await RefreshCoreAsync(cancellationToken).ConfigureAwait(true);
                StatusMessage = "File associated with the selected work.";
            },
            "Unable to associate the file.",
            cancellationToken);

    [RelayCommand]
    private Task CreateMovieAsync(CancellationToken cancellationToken) =>
        ExecuteAsync(
            async () =>
            {
                var proposal = RequireSelectedProposal();
                await SaveCorrectionsCoreAsync(cancellationToken).ConfigureAwait(true);
                if (SelectedWorkType != WorkType.Movie)
                {
                    throw new MediaIdentificationValidationException(
                        "Choose Movie as the corrected work type before creating it.");
                }

                await _service.CreateMovieAndAssociateAsync(proposal.Id, cancellationToken)
                    .ConfigureAwait(true);
                await RefreshCoreAsync(cancellationToken).ConfigureAwait(true);
                StatusMessage = "Movie created and file associated by explicit user action.";
            },
            "Unable to create the movie.",
            cancellationToken);

    [RelayCommand]
    private Task CreateEpisodeAsync(CancellationToken cancellationToken) =>
        ExecuteAsync(
            async () =>
            {
                var proposal = RequireSelectedProposal();
                await SaveCorrectionsCoreAsync(cancellationToken).ConfigureAwait(true);
                if (SelectedWorkType != WorkType.Episode || SelectedSeasonKind is null)
                {
                    throw new MediaIdentificationValidationException(
                        "Choose Episode and a season kind before creating it.");
                }

                var resolution = new NewEpisodeResolutionDto(
                    TitleText,
                    SelectedSeriesId,
                    SelectedSeriesId is null ? SeriesTitleText : null,
                    SelectedSeasonKind.Value,
                    SeasonNumber,
                    EpisodeNumber,
                    SelectedEpisodeType ?? EpisodeType.Standard);
                await _service.CreateEpisodeAndAssociateAsync(
                        proposal.Id,
                        resolution,
                        cancellationToken)
                    .ConfigureAwait(true);
                await RefreshCoreAsync(cancellationToken).ConfigureAwait(true);
                StatusMessage = "Episode created and file associated by explicit user action.";
            },
            "Unable to create the episode.",
            cancellationToken);

    [RelayCommand]
    private Task RejectProposalAsync(CancellationToken cancellationToken) =>
        ExecuteAsync(
            async () =>
            {
                var proposal = RequireSelectedProposal();
                await _service.RejectProposalAsync(proposal.Id, cancellationToken)
                    .ConfigureAwait(true);
                await RefreshCoreAsync(cancellationToken).ConfigureAwait(true);
                StatusMessage = "Proposal rejected. The physical file was preserved.";
            },
            "Unable to reject the proposal.",
            cancellationToken);

    private async Task RefreshCoreAsync(CancellationToken cancellationToken)
    {
        var proposals = await _service.GetReviewQueueAsync(1000, cancellationToken)
            .ConfigureAwait(true);
        var works = await _service.GetWorkOptionsAsync(cancellationToken).ConfigureAwait(true);
        var series = await _service.GetSeriesOptionsAsync(cancellationToken).ConfigureAwait(true);
        Proposals = new ObservableCollection<MediaIdentificationProposalDto>(proposals);
        Works = new ObservableCollection<MediaWorkOptionDto>(works);
        Series = new ObservableCollection<MediaWorkOptionDto>(series);
    }

    private async Task SaveCorrectionsCoreAsync(CancellationToken cancellationToken)
    {
        var proposal = RequireSelectedProposal();
        await _service.UpdateProposalAsync(
                proposal.Id,
                new MediaIdentificationEditDto(
                    TitleText,
                    ReleaseYear,
                    SelectedWorkType,
                    SeriesTitleText,
                    SeasonNumber,
                    SelectedSeasonKind,
                    EpisodeNumber,
                    SelectedEpisodeType),
                cancellationToken)
            .ConfigureAwait(true);
    }

    private async Task ExecuteAsync(
        Func<Task> operation,
        string failureMessage,
        CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        WarningMessage = string.Empty;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await operation().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Operation cancelled.";
            _logger.LogInformation("Local media identification operation cancelled.");
        }
        catch (MediaIdentificationException exception)
        {
            StatusMessage = exception.Message;
            WarningMessage = exception.Message;
            _logger.LogWarning(exception, "Local media identification operation rejected.");
        }
        catch (Exception exception)
        {
            StatusMessage = failureMessage;
            WarningMessage = "See the application log for details.";
            _logger.LogError(exception, "Local media identification operation failed.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private MediaIdentificationProposalDto RequireSelectedProposal() =>
        SelectedProposal
        ?? throw new MediaIdentificationValidationException("Select a proposal first.");

    private void ResetEditor()
    {
        TitleText = string.Empty;
        SeriesTitleText = string.Empty;
        ReleaseYear = null;
        SelectedWorkType = null;
        SeasonNumber = null;
        SelectedSeasonKind = null;
        EpisodeNumber = null;
        SelectedEpisodeType = null;
        SelectedWorkId = null;
        SelectedSeriesId = null;
    }

    private void UpdateSelectedWorkAvailability(Guid? workId) =>
        SelectedWorkHasActivePrimary = workId is Guid id
            && Works.Any(work => work.Id == id && work.HasActivePrimary);

    private static string DescribeAmbiguousField(string field) =>
        field switch
        {
            nameof(MediaIdentificationProposal.SuggestedTitle) => "episode/work title",
            nameof(MediaIdentificationProposal.SuggestedReleaseYear) => "release year",
            nameof(MediaIdentificationProposal.SuggestedWorkType) => "work type",
            nameof(MediaIdentificationProposal.SuggestedSeriesTitle) => "series title",
            nameof(MediaIdentificationProposal.SuggestedSeasonNumber) => "season number",
            nameof(MediaIdentificationProposal.SuggestedSeasonKind) => "season kind",
            nameof(MediaIdentificationProposal.SuggestedEpisodeNumber) => "episode number",
            nameof(MediaIdentificationProposal.SuggestedEpisodeType) => "episode type",
            _ => field
        };
}
