using Avalonia.Controls;
using CleanDroid.App.ViewModels;

namespace CleanDroid.App.Views;

public sealed partial class MainWindow : Window
{
    // Previewer only.
    public MainWindow()
    {
        InitializeComponent();
        if (!SystemMotion.AnimationsEnabled)
        {
            PageHost.PageTransition = null;
        }
    }

    public MainWindow(MainWindowViewModel viewModel)
        : this()
    {
        DataContext = viewModel;

        // Start once the window is up, so starting the adb server never delays the first frame.
        Opened += async (_, _) =>
        {
            viewModel.Devices.Start();
            await viewModel.Updates.CheckOnStartAsync().ConfigureAwait(true);
        };
    }
}
