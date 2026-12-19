using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using CleanDroid.App.ViewModels;

namespace CleanDroid.App.Views;

public sealed partial class PackageActions : UserControl
{
    private OutputLog? _output;

    public PackageActions()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Watch((DataContext as PackageActionViewModel)?.Output);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Watch(null);
        base.OnDetachedFromVisualTree(e);
    }

    private void Watch(OutputLog? output)
    {
        if (_output is not null)
        {
            _output.PropertyChanged -= OnOutputChanged;
        }

        _output = output;
        if (_output is not null)
        {
            _output.PropertyChanged += OnOutputChanged;
        }
    }

    // Follow the newest line, like a terminal.
    private void OnOutputChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OutputLog.Text))
        {
            Dispatcher.UIThread.Post(() => ConsoleScroller.ScrollToEnd(), DispatcherPriority.Background);
        }
    }
}
