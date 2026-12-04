using System.Windows;
using MyVidLib.Wpf.ViewModels;

namespace MyVidLib.Wpf;

public partial class MediaIdentificationWindow : Window
{
    public MediaIdentificationWindow(MediaIdentificationViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.RefreshCommand.ExecuteAsync(null);
    }
}
