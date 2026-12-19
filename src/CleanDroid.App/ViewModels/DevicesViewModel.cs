using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CleanDroid.App.Resources;
using CleanDroid.Core.Adb;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace CleanDroid.App.ViewModels;

public sealed partial class DeviceItemViewModel : ViewModelBase
{
    private static readonly CompositeFormat s_otherState = CompositeFormat.Parse(Strings.DeviceStateOtherFormat);

    public DeviceItemViewModel(AdbDevice device)
    {
        Serial = device.Serial;
        Update(device);
    }

    public string Serial { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReady), nameof(IsUnauthorized), nameof(IsProblem), nameof(StateText))]
    public partial AdbDevice Device { get; private set; }

    public string Title => Device.DisplayName;

    public bool IsReady => Device.State == AdbDeviceState.Ready;

    public bool IsUnauthorized => Device.State == AdbDeviceState.Unauthorized;

    public bool IsProblem => Device.State is AdbDeviceState.Offline or AdbDeviceState.Other;

    public string StateText => Device.State switch
    {
        AdbDeviceState.Ready => Strings.DeviceStateReady,
        AdbDeviceState.Unauthorized => Strings.DeviceStateUnauthorized,
        AdbDeviceState.Offline => Strings.DeviceStateOffline,
        _ => string.Format(CultureInfo.CurrentCulture, s_otherState, Device.RawState),
    };

    internal void Update(AdbDevice device)
    {
        Device = device;
        OnPropertyChanged(nameof(Title));
    }
}

/// <summary>
/// Devices adb can see. Polls <c>adb devices -l</c> every few seconds while the app runs, so plugging in a
/// phone or accepting the USB debugging prompt shows up without a click.
/// </summary>
public sealed partial class DevicesViewModel : ViewModelBase
{
    private static readonly TimeSpan s_pollInterval = TimeSpan.FromSeconds(3);

    private readonly IAdbClient _adb;
    private readonly ILogger<DevicesViewModel> _logger;
    private bool _started;
    private bool _refreshing;
    private DeviceItemViewModel? _lastActive;

    public DevicesViewModel(IAdbClient adb, ILogger<DevicesViewModel> logger)
    {
        _adb = adb;
        _logger = logger;
    }

    /// <summary>Raised when the device the debloat pages work on changes (another device, or it became ready).</summary>
    public event EventHandler? ActiveDeviceChanged;

    public ObservableCollection<DeviceItemViewModel> Items { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveDevice), nameof(HasActiveDevice), nameof(StatusText), nameof(IsSelectedUnauthorized))]
    public partial DeviceItemViewModel? Selected { get; set; }

    /// <summary>True until the first answer from adb.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial bool IsStarting { get; private set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial UserError? Error { get; private set; }

    public bool HasError => Error is not null;

    public bool HasDevices => Items.Count > 0;

    /// <summary>The selected device if adb can talk to it; the debloat pages work on this one.</summary>
    public DeviceItemViewModel? ActiveDevice => Selected is { IsReady: true } device ? device : null;

    public bool HasActiveDevice => ActiveDevice is not null;

    public bool IsSelectedUnauthorized => Selected?.IsUnauthorized == true;

    /// <summary>Sidebar status line.</summary>
    public string StatusText => ActiveDevice is { } device ? device.Title
        : Selected?.IsUnauthorized == true ? Strings.StatusUnauthorized
        : IsStarting ? Strings.StatusStarting
        : Strings.StatusNoDevice;

    /// <summary>Starts polling. Called once the window is up.</summary>
    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _ = PollAsync();
    }

    [RelayCommand]
    private Task RefreshAsync() => RefreshCoreAsync();

    partial void OnSelectedChanged(DeviceItemViewModel? value) => RaiseIfActiveChanged();

    private void RaiseIfActiveChanged()
    {
        if (!ReferenceEquals(_lastActive, ActiveDevice))
        {
            _lastActive = ActiveDevice;
            ActiveDeviceChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task PollAsync()
    {
        using var timer = new PeriodicTimer(s_pollInterval);
        do
        {
            await RefreshCoreAsync().ConfigureAwait(true);
        }
        while (await timer.WaitForNextTickAsync().ConfigureAwait(true));
    }

    private async Task RefreshCoreAsync()
    {
        if (_refreshing)
        {
            return;
        }

        _refreshing = true;
        try
        {
            var devices = await _adb.GetDevicesAsync().ConfigureAwait(true);
            Error = null;
            Merge(devices);
        }
        catch (AdbException ex)
        {
            // Logged once per change, not every poll.
            if (Error is null)
            {
                _logger.LogWarning(ex, "adb devices failed");
            }

            Error = UserError.From(Strings.DevicesAdbFailed, ex);
            Merge([]);
        }
        finally
        {
            _refreshing = false;
            IsStarting = false;
        }
    }

    private void Merge(IReadOnlyList<AdbDevice> devices)
    {
        foreach (var gone in Items.Where(i => devices.All(d => d.Serial != i.Serial)).ToList())
        {
            Items.Remove(gone);
        }

        foreach (var device in devices)
        {
            var existing = Items.FirstOrDefault(i => i.Serial == device.Serial);
            if (existing is null)
            {
                Items.Add(new DeviceItemViewModel(device));
            }
            else
            {
                existing.Update(device);
            }
        }

        // Keep the user's choice; otherwise prefer a ready device.
        if (Selected is null || !Items.Contains(Selected))
        {
            Selected = Items.FirstOrDefault(i => i.IsReady) ?? Items.FirstOrDefault();
        }

        OnPropertyChanged(nameof(HasDevices));
        OnPropertyChanged(nameof(ActiveDevice));
        OnPropertyChanged(nameof(HasActiveDevice));
        OnPropertyChanged(nameof(IsSelectedUnauthorized));
        OnPropertyChanged(nameof(StatusText));
        RaiseIfActiveChanged();
    }
}
