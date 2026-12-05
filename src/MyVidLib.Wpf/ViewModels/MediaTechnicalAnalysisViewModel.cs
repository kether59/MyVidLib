using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyVidLib.Application.Library;

namespace MyVidLib.Wpf.ViewModels;

public partial class MediaTechnicalAnalysisViewModel : ObservableObject
{
    private readonly IMediaTechnicalAnalysisService _service;

    [ObservableProperty]
    private ObservableCollection<MediaTechnicalViewDto> _analyses = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReanalyzeSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelSelectedCommand))]
    private MediaTechnicalViewDto? _selectedAnalysis;

    [ObservableProperty]
    private MediaTechnicalCountersDto _counters =
        new(0, 0, 0, 0, 0, 0, 0);

    [ObservableProperty]
    private string _statusMessage = "Technical media analysis ready.";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelSelectedCommand))]
    private string _currentFile = "None";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeEligibleCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReanalyzeSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelSelectedCommand))]
    private bool _isBusy;

    public MediaTechnicalAnalysisViewModel(IMediaTechnicalAnalysisService service)
    {
        _service = service;
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        try
        {
            Analyses = new ObservableCollection<MediaTechnicalViewDto>(
                await _service.GetAnalysesAsync(cancellationToken).ConfigureAwait(true));
            Counters = await _service.GetCountersAsync(cancellationToken).ConfigureAwait(true);
            StatusMessage = $"{Counters.Eligible} eligible file(s).";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanAnalyzeEligible))]
    private async Task AnalyzeEligibleAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        try
        {
            var progress = new Progress<MediaTechnicalProgressDto>(value =>
            {
                CurrentFile = value.RelativePath;
                StatusMessage = $"{value.Status}: {value.RelativePath}";
            });
            var count = await _service.AnalyzeEligibleAsync(progress, cancellationToken).ConfigureAwait(true);
            await RefreshCoreAsync(cancellationToken).ConfigureAwait(true);
            StatusMessage = $"{count} analysis request(s) completed.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanAnalyzeSelected))]
    private async Task ReanalyzeSelectedAsync(CancellationToken cancellationToken)
    {
        if (SelectedAnalysis is null)
        {
            return;
        }

        var selectedPath = SelectedAnalysis.RelativePath;
        IsBusy = true;
        try
        {
            CurrentFile = selectedPath;
            var progress = new Progress<MediaTechnicalProgressDto>(value =>
                StatusMessage = $"{value.Status}: {value.RelativePath}");
            var result = await _service.AnalyzeAsync(
                SelectedAnalysis.MediaFileId,
                true,
                progress,
                cancellationToken).ConfigureAwait(true);
            await RefreshCoreAsync(cancellationToken).ConfigureAwait(true);
            StatusMessage = result.Status == MediaTechnicalRequestStatus.Succeeded
                ? $"Analysis completed: {selectedPath}"
                : $"{result.Status}: {result.ErrorMessage}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanRefresh() => !IsBusy;

    private bool CanAnalyzeEligible() => !IsBusy;

    private bool CanAnalyzeSelected() => SelectedAnalysis is not null && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanCancelSelected))]
    private void CancelSelected()
    {
        if (SelectedAnalysis is not null)
        {
            _service.Cancel(SelectedAnalysis.MediaFileId);
            StatusMessage = "Cancellation requested.";
        }
    }

    private bool CanCancelSelected() =>
        IsBusy && SelectedAnalysis is not null &&
        string.Equals(SelectedAnalysis.RelativePath, CurrentFile, StringComparison.Ordinal);

    private async Task RefreshCoreAsync(CancellationToken cancellationToken)
    {
        var selectedId = SelectedAnalysis?.MediaFileId;
        var refreshed = await _service.GetAnalysesAsync(cancellationToken).ConfigureAwait(true);
        Analyses = new ObservableCollection<MediaTechnicalViewDto>(refreshed);
        SelectedAnalysis = selectedId is Guid id
            ? refreshed.FirstOrDefault(analysis => analysis.MediaFileId == id)
            : null;
        Counters = await _service.GetCountersAsync(cancellationToken).ConfigureAwait(true);
    }
}
