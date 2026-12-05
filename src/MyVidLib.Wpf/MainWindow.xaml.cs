using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using MyVidLib.Wpf.ViewModels;

namespace MyVidLib.Wpf;

/// <summary>
/// Main window code-behind. DataContext is injected via DI.
/// No business logic lives here.
/// </summary>
public partial class MainWindow : Window
{
    private readonly IServiceScopeFactory _scopeFactory;

    public MainWindow(MainViewModel viewModel, IServiceScopeFactory scopeFactory)
    {
        InitializeComponent();
        DataContext = viewModel;
        _scopeFactory = scopeFactory;
        Loaded += (_, _) =>
        {
            viewModel.RefreshSourcesCommand.ExecuteAsync(null);
        };
    }

    private void OpenIdentificationReview(object sender, RoutedEventArgs e)
    {
        var scope = _scopeFactory.CreateScope();
        var viewModel = scope.ServiceProvider
            .GetRequiredService<MediaIdentificationViewModel>();
        var window = new MediaIdentificationWindow(viewModel) { Owner = this };
        window.Closed += (_, _) => scope.Dispose();
        window.Show();
    }

    private void OpenTechnicalAnalysis(object sender, RoutedEventArgs e)
    {
        var scope = _scopeFactory.CreateScope();
        var viewModel = scope.ServiceProvider
            .GetRequiredService<MediaTechnicalAnalysisViewModel>();
        var window = new MediaTechnicalAnalysisWindow(viewModel) { Owner = this };
        window.Closed += (_, _) => scope.Dispose();
        window.Show();
    }
}
