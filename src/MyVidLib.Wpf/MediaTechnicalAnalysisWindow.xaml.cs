using System.Windows;
using Microsoft.Win32;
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

    private void BrowseFFprobe_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select FFprobe executable",
            Filter = "FFprobe executable (ffprobe.exe)|ffprobe.exe|Executable files (*.exe)|*.exe|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) == true &&
            DataContext is MediaTechnicalAnalysisViewModel viewModel)
        {
            viewModel.FFprobePath = dialog.FileName;
        }
    }
}
