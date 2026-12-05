using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MyVidLib.Application.Library;
using MyVidLib.Domain.Media;
using System.Collections.ObjectModel;
using Microsoft.Win32;

namespace MyVidLib.Wpf.ViewModels;

/// <summary>
/// ViewModel for managing local MediaRoot sources.
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly ILogger<MainViewModel> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private string? _pendingUpdatePath;

    [ObservableProperty]
    private ObservableCollection<MediaRootDto> _mediaRoots = [];

    [ObservableProperty]
    private ObservableCollection<MediaScanDto> _recentScans = [];

    [ObservableProperty]
    private ObservableCollection<MediaScanDto> _deletedSourceScans = [];

    [ObservableProperty]
    private string _scanProgressMessage = "Select a source to scan.";

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private bool _isScanCancellationRequested;

    [NotifyCanExecuteChangedFor(nameof(ScanSelectedSourceCommand))]
    [ObservableProperty]
    private MediaRootDto? _selectedMediaRoot;

    [ObservableProperty]
    private string _nameText = string.Empty;

    [ObservableProperty]
    private string _pathText = string.Empty;

    [ObservableProperty]
    private PathCaseMode _selectedPathCaseMode = PathCaseMode.Insensitive;

    [ObservableProperty]
    private string _statusMessage = "Ready.";

    [ObservableProperty]
    private string _warningMessage = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanSelectedSourceCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isAvailable;

    public string VersionInfo => "M1.4 – Local media identification";

    public IReadOnlyList<PathCaseModeOption> PathCaseModes { get; } =
    [
        new(PathCaseMode.Insensitive, "Insensible à la casse"),
        new(PathCaseMode.Sensitive, "Sensible à la casse")
    ];

    public bool CanCancelScan => IsScanning && !IsScanCancellationRequested;

    public MainViewModel(
        ILogger<MainViewModel> logger,
        IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _logger.LogInformation("MainViewModel created for M1.3.");
    }

    partial void OnSelectedMediaRootChanged(MediaRootDto? value)
    {
        _pendingUpdatePath = null;
        WarningMessage = string.Empty;
        if (value is null)
        {
            NameText = string.Empty;
            PathText = string.Empty;
            SelectedPathCaseMode = PathCaseMode.Insensitive;
            IsAvailable = false;
            RecentScans.Clear();
            ScanProgressMessage = "Select a source to scan.";
            return;
        }

        NameText = value.Name;
        PathText = value.AbsolutePath;
        SelectedPathCaseMode = value.PathCaseMode;
        IsAvailable = value.AvailabilityStatus == MediaRootAvailabilityStatus.Accessible;
        RecentScans.Clear();
        ScanProgressMessage = "Load scan history or start a scan.";
    }

    partial void OnSelectedPathCaseModeChanged(PathCaseMode value)
    {
        OnPropertyChanged(nameof(SelectedPathCaseModeDisplay));
    }

    public string SelectedPathCaseModeDisplay =>
        SelectedPathCaseMode == PathCaseMode.Sensitive
            ? "Sensible à la casse"
            : "Insensible à la casse";

    partial void OnIsScanningChanged(bool value)
    {
        OnPropertyChanged(nameof(CanCancelScan));
    }

    public sealed record PathCaseModeOption(PathCaseMode Mode, string DisplayName);

    partial void OnIsScanCancellationRequestedChanged(bool value)
    {
        OnPropertyChanged(nameof(CanCancelScan));
    }

    [RelayCommand]
    private async Task RefreshSourcesAsync(CancellationToken cancellationToken)
    {
        await ExecuteAsync(async service =>
        {
            var roots = await service.GetAllAsync(cancellationToken).ConfigureAwait(true);
            MediaRoots = new ObservableCollection<MediaRootDto>(roots);
            if (SelectedMediaRoot is not null)
            {
                SelectedMediaRoot = MediaRoots.FirstOrDefault(
                    root => root.Id == SelectedMediaRoot.Id);
            }
            StatusMessage = MediaRoots.Count == 0
                ? "No media sources configured."
                : $"{MediaRoots.Count} media source(s).";
        }, cancellationToken).ConfigureAwait(false);
    }

    [RelayCommand]
    private async Task AddSourceAsync(CancellationToken cancellationToken)
    {
        await ExecuteAsync(async service =>
        {
            var dto = await service.AddAsync(
                    NameText,
                    PathText,
                    SelectedPathCaseMode,
                    cancellationToken)
                .ConfigureAwait(true);
            await RefreshSourcesCoreAsync(cancellationToken).ConfigureAwait(true);
            SelectedMediaRoot = MediaRoots.FirstOrDefault(root => root.Id == dto.Id);
            StatusMessage = $"Source '{dto.Name}' added.";
            WarningMessage = string.Empty;
        }, cancellationToken).ConfigureAwait(false);
    }

    [RelayCommand]
    private async Task UpdateSourceAsync(CancellationToken cancellationToken)
    {
        if (SelectedMediaRoot is null)
        {
            StatusMessage = "Select a source before modifying it.";
            return;
        }

        if (!string.Equals(
                SelectedMediaRoot.AbsolutePath,
                PathText.Trim(),
                StringComparison.OrdinalIgnoreCase)
            && _pendingUpdatePath != PathText.Trim())
        {
            _pendingUpdatePath = PathText.Trim();
            WarningMessage =
                "Changing the path keeps this source ID. Existing indexed files are reconciled "
                + "only after complete scans; physical files are never changed.";
            StatusMessage = "Confirm the path modification.";
            return;
        }

        await ExecuteAsync(async service =>
        {
            var dto = await service.UpdateAsync(
                    SelectedMediaRoot.Id,
                    NameText,
                    PathText,
                    SelectedPathCaseMode,
                    cancellationToken)
                .ConfigureAwait(true);
            await RefreshSourcesCoreAsync(cancellationToken).ConfigureAwait(true);
            SelectedMediaRoot = MediaRoots.FirstOrDefault(root => root.Id == dto.Id);
            _pendingUpdatePath = null;
            WarningMessage = string.Empty;
            StatusMessage = $"Source '{dto.Name}' updated.";
        }, cancellationToken).ConfigureAwait(false);
    }

    [RelayCommand]
    private async Task EnableSourceAsync(CancellationToken cancellationToken)
    {
        await SetEnabledCoreAsync(true, cancellationToken).ConfigureAwait(false);
    }

    [RelayCommand]
    private async Task DisableSourceAsync(CancellationToken cancellationToken)
    {
        await SetEnabledCoreAsync(false, cancellationToken).ConfigureAwait(false);
    }

    private async Task SetEnabledCoreAsync(
        bool isEnabled,
        CancellationToken cancellationToken)
    {
        if (SelectedMediaRoot is null)
        {
            StatusMessage = "Select a source first.";
            return;
        }

        await ExecuteAsync(async service =>
        {
            var dto = await service.SetEnabledAsync(
                    SelectedMediaRoot.Id,
                    isEnabled,
                    cancellationToken)
                .ConfigureAwait(true);
            await RefreshSourcesCoreAsync(cancellationToken).ConfigureAwait(true);
            SelectedMediaRoot = MediaRoots.FirstOrDefault(root => root.Id == dto.Id);
            StatusMessage = isEnabled
                ? $"Source '{dto.Name}' enabled."
                : $"Source '{dto.Name}' disabled.";
        }, cancellationToken).ConfigureAwait(false);
    }

    [RelayCommand]
    private async Task RefreshAvailabilityAsync(CancellationToken cancellationToken)
    {
        if (SelectedMediaRoot is null)
        {
            StatusMessage = "Select a source first.";
            return;
        }

        await ExecuteAsync(async service =>
        {
            var dto = await service.RefreshAvailabilityAsync(
                    SelectedMediaRoot.Id,
                    cancellationToken)
                .ConfigureAwait(true);
            await RefreshSourcesCoreAsync(cancellationToken).ConfigureAwait(true);
            SelectedMediaRoot = MediaRoots.FirstOrDefault(root => root.Id == dto.Id);
            StatusMessage =
                $"Availability: {dto.AvailabilityStatus}. "
                + $"Diagnostic: {dto.AvailabilityDiagnostic}.";
        }, cancellationToken).ConfigureAwait(false);
    }

    [RelayCommand]
    private async Task RefreshScanHistoryAsync(CancellationToken cancellationToken)
    {
        if (SelectedMediaRoot is null)
        {
            ScanProgressMessage = "Select a source to view scan history.";
            return;
        }

        await ExecuteScannerAsync(async scanner =>
        {
            await RefreshScanHistoryCoreAsync(
                    scanner,
                    SelectedMediaRoot.Id,
                    cancellationToken)
                .ConfigureAwait(true);
            ScanProgressMessage = RecentScans.Count == 0
                ? "No scan history for this source."
                : $"{RecentScans.Count} recent scan(s).";
        }, cancellationToken).ConfigureAwait(false);
    }

    [RelayCommand]
    private async Task LoadDeletedSourceScanHistoryAsync(CancellationToken cancellationToken)
    {
        await ExecuteScannerAsync(async scanner =>
        {
            var scans = await scanner.GetRecentOrphanedScansAsync(50, cancellationToken)
                .ConfigureAwait(true);
            DeletedSourceScans = new ObservableCollection<MediaScanDto>(scans);
            ScanProgressMessage = scans.Count == 0
                ? "No scans for deleted sources."
                : $"{scans.Count} recent scan(s) for deleted sources.";
        }, cancellationToken).ConfigureAwait(false);
    }

    [RelayCommand(CanExecute = nameof(CanScanSelectedSource))]
    private async Task ScanSelectedSourceAsync(CancellationToken cancellationToken)
    {
        if (SelectedMediaRoot is null)
        {
            return;
        }

        var rootId = SelectedMediaRoot.Id;
        IsBusy = true;
        IsScanCancellationRequested = false;
        IsScanning = true;
        WarningMessage = string.Empty;
        ScanProgressMessage = "Starting scan...";
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var scanner = scope.ServiceProvider.GetRequiredService<IMediaScannerService>();
            var progress = new Progress<MediaScanProgressDto>(update =>
            {
                if (IsScanCancellationRequested)
                {
                    return;
                }

                var directory = string.IsNullOrEmpty(update.RelativeDirectoryPath)
                    ? PathText
                    : update.RelativeDirectoryPath;
                ScanProgressMessage =
                    $"Scanned {update.DirectoriesScanned} folder(s); "
                    + $"{update.FilesDiscoveredCount} video file(s) found. {directory}";
            });

            var result = await scanner.ScanAsync(
                    rootId,
                    Guid.NewGuid().ToString("N"),
                    progress,
                    cancellationToken)
                .ConfigureAwait(true);
            await RefreshSourcesCoreAsync(CancellationToken.None).ConfigureAwait(true);
            SelectedMediaRoot = MediaRoots.FirstOrDefault(root => root.Id == rootId);
            await RefreshScanHistoryCoreAsync(scanner, rootId, CancellationToken.None)
                .ConfigureAwait(true);
            StatusMessage =
                $"Scan {result.Status}: {result.FilesAddedCount} added, "
                + $"{result.FilesChangedCount} changed, "
                + $"{result.FilesMarkedMissingCount} missing, "
                + $"{result.ErrorCount} error(s).";
            ScanProgressMessage = result.Status == ScanStatus.Completed
                ? "Scan complete."
                : $"Scan ended with status {result.Status}.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Scan cancelled. Observed files were preserved.";
            ScanProgressMessage =
                "Annulation terminée — aucune opération filesystem du scan n'est encore active.";
            _logger.LogInformation("M1.3 media scan cancelled.");
            try
            {
                await RefreshScanHistoryCoreAsync(rootId).ConfigureAwait(true);
            }
            catch (Exception exception)
            {
                WarningMessage =
                    "The scan was cancelled, but its history could not be refreshed.";
                _logger.LogError(exception, "Unable to refresh history after scan cancellation.");
            }
        }
        catch (MediaScanAlreadyActiveException exception)
        {
            StatusMessage = "A scan is already running or waiting for this source.";
            ScanProgressMessage = StatusMessage;
            _logger.LogInformation(exception, "A duplicate media scan request was rejected.");
        }
        catch (MediaRootNotFoundException exception)
        {
            StatusMessage = "The selected source no longer exists.";
            WarningMessage = exception.Message;
            ScanProgressMessage = "Scan could not start.";
            _logger.LogWarning(exception, "M1.3 media scan source was not found.");
        }
        catch (MediaScanRootDisabledException exception)
        {
            StatusMessage = "Enable the selected source before scanning.";
            WarningMessage = StatusMessage;
            ScanProgressMessage = "Scan could not start.";
            _logger.LogWarning(exception, "M1.3 media scan source is disabled.");
        }
        catch (Exception exception)
        {
            StatusMessage = "Unable to complete the scan.";
            WarningMessage = "The media source could not be scanned. See the application log.";
            ScanProgressMessage = "Scan failed.";
            _logger.LogError(exception, "M1.3 media scan failed.");
        }
        finally
        {
            IsScanning = false;
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void CancelScan()
    {
        if (!CanCancelScan)
        {
            return;
        }

        IsScanCancellationRequested = true;
        ScanProgressMessage =
            "Annulation demandée — attente de la fin de l'opération système en cours…";
        ScanSelectedSourceCommand.Cancel();
    }

    [RelayCommand]
    private async Task RemoveSourceAsync(CancellationToken cancellationToken)
    {
        if (SelectedMediaRoot is null)
        {
            StatusMessage = "Select a source first.";
            return;
        }

        await ExecuteAsync(async service =>
        {
            await service.RemoveAsync(SelectedMediaRoot.Id, cancellationToken).ConfigureAwait(true);
            await RefreshSourcesCoreAsync(cancellationToken).ConfigureAwait(true);
            SelectedMediaRoot = null;
            StatusMessage = "Source removed. Indexed media and physical files were preserved.";
        }, cancellationToken).ConfigureAwait(false);
    }

    [RelayCommand]
    private void BrowseForFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select a media source",
            Multiselect = false
        };
        if (dialog.ShowDialog() == true)
        {
            PathText = dialog.FolderName;
            WarningMessage = string.Empty;
        }
    }

    private async Task RefreshSourcesCoreAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<MediaRootService>();
        var roots = await service.GetAllAsync(cancellationToken).ConfigureAwait(true);
        MediaRoots = new ObservableCollection<MediaRootDto>(roots);
    }

    private bool CanScanSelectedSource()
    {
        return !IsBusy
            && SelectedMediaRoot?.AvailabilityStatus == MediaRootAvailabilityStatus.Accessible;
    }

    private async Task RefreshScanHistoryCoreAsync(
        IMediaScannerService scanner,
        Guid mediaRootId,
        CancellationToken cancellationToken)
    {
        var scans = await scanner.GetRecentScansAsync(
                mediaRootId,
                10,
                cancellationToken)
            .ConfigureAwait(true);
        RecentScans = new ObservableCollection<MediaScanDto>(scans);
    }

    private async Task RefreshScanHistoryCoreAsync(Guid mediaRootId)
    {
        using var scope = _scopeFactory.CreateScope();
        var scanner = scope.ServiceProvider.GetRequiredService<IMediaScannerService>();
        await RefreshScanHistoryCoreAsync(scanner, mediaRootId, CancellationToken.None)
            .ConfigureAwait(true);
    }

    private async Task ExecuteScannerAsync(
        Func<IMediaScannerService, Task> operation,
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
            using var scope = _scopeFactory.CreateScope();
            var scanner = scope.ServiceProvider.GetRequiredService<IMediaScannerService>();
            await operation(scanner).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Operation cancelled.";
            _logger.LogInformation("M1.3 scan history operation cancelled.");
        }
        catch (Exception exception)
        {
            StatusMessage = "Unable to load scan history.";
            WarningMessage = "Scan history could not be loaded. See the application log.";
            _logger.LogError(exception, "M1.3 scan history operation failed.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ExecuteAsync(
        Func<MediaRootService, Task> operation,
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
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<MediaRootService>();
            await operation(service).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Operation cancelled.";
            _logger.LogInformation("M1.2 media source operation cancelled.");
        }
        catch (MediaRootException exception)
        {
            StatusMessage = exception.Message;
            WarningMessage = exception.Message;
            _logger.LogWarning(
                exception,
                "M1.2 media source operation rejected.");
        }
        catch (Exception exception)
        {
            StatusMessage = "Unable to complete the operation.";
            WarningMessage = "The source could not be changed. See the application log.";
            _logger.LogError(
                exception,
                "M1.2 media source operation failed.");
        }
        finally
        {
            IsBusy = false;
        }
    }
}
