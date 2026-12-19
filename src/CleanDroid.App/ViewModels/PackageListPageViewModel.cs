using System.Globalization;
using System.Text;
using CleanDroid.App.Resources;
using CleanDroid.Core.Adb;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace CleanDroid.App.ViewModels;

/// <summary>ProDebloat and Restore: a filterable list of the device's packages, picked one by one.</summary>
public abstract partial class PackageListPageViewModel : PackageActionViewModel
{
    private static readonly CompositeFormat s_selectedFormat = CompositeFormat.Parse(Strings.ProSelectedFormat);

    private readonly ILogger _logger;
    private List<PackageItemViewModel> _all = [];
    private string? _loadedSerial;

    protected PackageListPageViewModel(IAdbClient adb, DevicesViewModel devices, OutputLog output, ILogger logger)
        : base(adb, devices, output)
    {
        _logger = logger;
    }

    [ObservableProperty]
    public partial IReadOnlyList<PackageItemViewModel> Packages { get; private set; } = [];

    [ObservableProperty]
    public partial string? Filter { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    public partial UserError? LoadError { get; private set; }

    /// <summary>Loaded, but the device has nothing to show.</summary>
    public bool IsEmpty => !IsLoading && LoadError is null && _loadedSerial is not null && _all.Count == 0;

    public string SelectedText => string.Format(CultureInfo.CurrentCulture, s_selectedFormat, SelectedPackages.Count, _all.Count);

    protected IReadOnlyList<PackageItemViewModel> SelectedItems => _all.Where(p => p.IsChecked).ToList();

    protected override IReadOnlyList<string> SelectedPackages => _all.Where(p => p.IsChecked).Select(p => p.Package).ToList();

    /// <summary>The packages to list for this device.</summary>
    protected abstract Task<IReadOnlyList<string>> LoadPackagesAsync(string serial);

    /// <summary>Sentence for a failed load.</summary>
    protected abstract string LoadFailedMessage { get; }

    protected override Task OnDeviceChangedAsync() => LoadAsync(force: false);

    protected override Task OnRunFinishedAsync() => LoadAsync(force: true);

    partial void OnFilterChanged(string? value) => ApplyFilter();

    [RelayCommand]
    private Task ReloadAsync() => LoadAsync(force: true);

    [RelayCommand]
    private void ClearSelection()
    {
        foreach (var item in _all.Where(p => p.IsChecked))
        {
            item.IsChecked = false;
        }
    }

    private async Task LoadAsync(bool force)
    {
        var device = Devices.ActiveDevice;
        if (device is null)
        {
            _loadedSerial = null;
            SetPackages([]);
            return;
        }

        if (IsLoading || IsRunning || (!force && _loadedSerial == device.Serial))
        {
            return;
        }

        IsLoading = true;
        LoadError = null;
        try
        {
            var names = await LoadPackagesAsync(device.Serial).ConfigureAwait(true);
            var keep = _all.Where(p => p.IsChecked).Select(p => p.Package).ToHashSet(StringComparer.Ordinal);
            _loadedSerial = device.Serial;
            SetPackages(names.Select(n => new PackageItemViewModel(n, OnItemChanged, keep.Contains(n))).ToList());
        }
        catch (AdbException ex)
        {
            _logger.LogWarning(ex, "Package list failed");
            LoadError = UserError.From(LoadFailedMessage, ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void SetPackages(List<PackageItemViewModel> items)
    {
        _all = items;
        ApplyFilter();
        OnItemChanged();
        OnPropertyChanged(nameof(IsEmpty));
    }

    /// <summary>Matches the package name and the catalog name ("photos" finds Google Photos).</summary>
    private void ApplyFilter()
    {
        var filter = Filter?.Trim();
        Packages = string.IsNullOrEmpty(filter)
            ? _all
            : _all.Where(p => p.Package.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || p.Title.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void OnItemChanged()
    {
        OnPropertyChanged(nameof(SelectedText));
        OnSelectionChanged();
    }
}
