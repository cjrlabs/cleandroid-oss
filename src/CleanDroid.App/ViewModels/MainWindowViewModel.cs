using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CleanDroid.App.ViewModels;

/// <summary>Sidebar order. The navigation ListBox in MainWindow.axaml uses the same order.</summary>
public enum AppPage
{
    Devices,
    EasyDebloat,
    ProDebloat,
    Restore,
    Help,
    Settings,
}

public sealed partial class MainWindowViewModel : ViewModelBase
{
    private readonly Dictionary<AppPage, PageViewModel> _pages;

    public MainWindowViewModel(DevicesViewModel devices, EasyDebloatViewModel easy, ProDebloatViewModel pro, RestoreViewModel restore, SettingsPageViewModel settings, UpdatesViewModel updates)
    {
        Devices = devices;
        Updates = updates;
        _pages = new()
        {
            [AppPage.Devices] = new DevicesPageViewModel(devices),
            [AppPage.EasyDebloat] = easy,
            [AppPage.ProDebloat] = pro,
            [AppPage.Restore] = restore,
            [AppPage.Help] = new HelpPageViewModel(),
            [AppPage.Settings] = settings,
        };
        CurrentPage = _pages[AppPage.Devices];
    }

    public DevicesViewModel Devices { get; }

    public UpdatesViewModel Updates { get; }

    [ObservableProperty]
    public partial int SelectedPageIndex { get; set; }

    [ObservableProperty]
    public partial PageViewModel CurrentPage { get; private set; }

    /// <summary>Sidebar "Update available" opens the settings page.</summary>
    [RelayCommand]
    private void ShowUpdates() => SelectedPageIndex = (int)AppPage.Settings;

    /// <summary>The device status in the sidebar opens the devices page.</summary>
    [RelayCommand]
    private void ShowDevices() => SelectedPageIndex = (int)AppPage.Devices;

    partial void OnSelectedPageIndexChanged(int value)
    {
        if (Enum.IsDefined((AppPage)value))
        {
            var next = _pages[(AppPage)value];
            if (next != CurrentPage)
            {
                CurrentPage.OnNavigatedFrom();
                CurrentPage = next;
                next.OnNavigatedTo();
            }
        }
    }
}

public sealed class DevicesPageViewModel(DevicesViewModel devices) : PageViewModel
{
    public DevicesViewModel Devices { get; } = devices;
}

public sealed class HelpPageViewModel : PageViewModel;
