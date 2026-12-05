using System.Windows;
using MyVidLib.Wpf.ViewModels;

namespace MyVidLib.Wpf;

public partial class MediaTechnicalAnalysisWindow : Window
{
    public MediaTechnicalAnalysisWindow(MediaTechnicalAnalysisViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) => viewModel.RefreshCommand.ExecuteAsync(null);
    }
}
