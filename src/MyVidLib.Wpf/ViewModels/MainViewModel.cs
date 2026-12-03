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
    private bool _isBusy;

    [ObservableProperty]
    private bool _isAvailable;

    public string VersionInfo => "M1.2 – Media source management";

    public IReadOnlyList<PathCaseMode> PathCaseModes { get; } =
        [PathCaseMode.Insensitive, PathCaseMode.Sensitive];

    public MainViewModel(
        ILogger<MainViewModel> logger,
        IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _logger.LogInformation("MainViewModel created for M1.2.");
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
            return;
        }

        NameText = value.Name;
        PathText = value.AbsolutePath;
        SelectedPathCaseMode = value.PathCaseMode;
        IsAvailable = value.AvailabilityStatus == MediaRootAvailabilityStatus.Accessible;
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
                "Changing the path keeps this source ID but existing MediaFile references "
                + "may become temporarily unavailable. M1.3 will reconcile these references.";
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
