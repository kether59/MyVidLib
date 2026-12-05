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
    private MediaTechnicalViewDto? _selectedAnalysis;

    [ObservableProperty]
    private MediaTechnicalCountersDto _counters =
        new(0, 0, 0, 0, 0, 0, 0);

    [ObservableProperty]
    private string _statusMessage = "Technical media analysis ready.";

    [ObservableProperty]
    private string _currentFile = "None";

    [ObservableProperty]
    private bool _isBusy;

    public MediaTechnicalAnalysisViewModel(IMediaTechnicalAnalysisService service)
    {
        _service = service;
    }

    [RelayCommand]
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

    [RelayCommand]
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

        IsBusy = true;
        try
        {
            CurrentFile = SelectedAnalysis.RelativePath;
            var progress = new Progress<MediaTechnicalProgressDto>(value =>
                StatusMessage = $"{value.Status}: {value.RelativePath}");
            var result = await _service.AnalyzeAsync(
                SelectedAnalysis.MediaFileId,
                true,
                progress,
                cancellationToken).ConfigureAwait(true);
            await RefreshCoreAsync(cancellationToken).ConfigureAwait(true);
            StatusMessage = result.Status == MediaTechnicalRequestStatus.Succeeded
                ? $"Analysis completed: {SelectedAnalysis?.RelativePath}"
                : $"{result.Status}: {result.ErrorMessage}";
        }
        finally
        {
            IsBusy = false;
        }
    }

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

    private bool CanCancelSelected() => SelectedAnalysis is not null;

    private async Task RefreshCoreAsync(CancellationToken cancellationToken)
    {
        Analyses = new ObservableCollection<MediaTechnicalViewDto>(
            await _service.GetAnalysesAsync(cancellationToken).ConfigureAwait(true));
        Counters = await _service.GetCountersAsync(cancellationToken).ConfigureAwait(true);
    }
}
