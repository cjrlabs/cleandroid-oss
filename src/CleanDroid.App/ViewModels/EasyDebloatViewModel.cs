using System.Globalization;
using System.Text;
using CleanDroid.App.Resources;
using CleanDroid.Core.Adb;
using CleanDroid.Core.Debloat;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace CleanDroid.App.ViewModels;

/// <summary>One card on the EasyDebloat page. The manufacturer card has no list of its own (the brand picker decides).</summary>
public sealed record PresetChoice(string Title, string Hint, DebloatList? List)
{
    public bool IsManufacturer => List is null;
}

/// <summary>
/// EasyDebloat: ready-made lists from the package catalog. The preview shows exactly what would be removed: the
/// list's packages that are on the connected phone, recommended ones preselected, optional ones for the user to tick.
/// </summary>
public sealed partial class EasyDebloatViewModel : PackageActionViewModel
{
    private static readonly CompositeFormat s_confirm = CompositeFormat.Parse(Strings.DebloatConfirmFormat);
    private static readonly CompositeFormat s_startLog = CompositeFormat.Parse(Strings.OutputStartFormat);
    private static readonly CompositeFormat s_summary = CompositeFormat.Parse(Strings.DebloatSummaryFormat);
    private static readonly CompositeFormat s_onDevice = CompositeFormat.Parse(Strings.EasyOnDeviceFormat);
    private static readonly CompositeFormat s_notChecked = CompositeFormat.Parse(Strings.EasyNotCheckedFormat);
    private static readonly CompositeFormat s_missing = CompositeFormat.Parse(Strings.EasyMissingFormat);
    private static readonly CompositeFormat s_selected = CompositeFormat.Parse(Strings.EasySelectedFormat);

    private readonly ILogger<EasyDebloatViewModel> _logger;

    /// <summary>Packages installed on the active device; null while unknown (no device, not loaded yet).</summary>
    private HashSet<string>? _installed;
    private string? _installedSerial;

    public EasyDebloatViewModel(IAdbClient adb, DevicesViewModel devices, OutputLog output, ILogger<EasyDebloatViewModel> logger)
        : base(adb, devices, output)
    {
        _logger = logger;
        Choices =
        [
            new(Strings.EasyGoogleTitle, Strings.EasyGoogleHint, PackageCatalog.GetList("google")),
            new(Strings.EasySystemTitle, Strings.EasySystemHint, PackageCatalog.GetList("system")),
            new(Strings.EasyThirdPartyTitle, Strings.EasyThirdPartyHint, PackageCatalog.GetList("thirdparty")),
            new(Strings.EasyManufacturerTitle, Strings.EasyManufacturerHint, null),
        ];
        Brands = PackageCatalog.Lists.Where(l => l.Kind == ListKind.Manufacturer).ToList();
        SelectedBrand = Brands[0];
        SelectedChoice = Choices[0];
    }

    public IReadOnlyList<PresetChoice> Choices { get; }

    public IReadOnlyList<DebloatList> Brands { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBrandPickerVisible))]
    public partial PresetChoice SelectedChoice { get; set; }

    [ObservableProperty]
    public partial DebloatList SelectedBrand { get; set; }

    public bool IsBrandPickerVisible => SelectedChoice?.IsManufacturer == true;

    /// <summary>Rows that would be removed: the list's packages on the device (all of them while unknown).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PackageItemViewModel> Items { get; private set; } = [];

    /// <summary>The list's packages that aren't on the device (folded away).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PackageItemViewModel> MissingItems { get; private set; } = [];

    [ObservableProperty]
    public partial bool IsChecking { get; private set; }

    [ObservableProperty]
    public partial UserError? LoadError { get; private set; }

    public string PreviewText => _installed is null
        ? string.Format(CultureInfo.CurrentCulture, s_notChecked, CurrentList.Packages.Count)
        : string.Format(CultureInfo.CurrentCulture, s_onDevice, Items.Count, CurrentList.Packages.Count);

    public string MissingText => string.Format(CultureInfo.CurrentCulture, s_missing, MissingItems.Count);

    public bool HasMissing => MissingItems.Count > 0;

    public bool IsNothingOnDevice => _installed is not null && Items.Count == 0;

    public string SelectedText => string.Format(CultureInfo.CurrentCulture, s_selected, SelectedPackages.Count);

    public override string ConfirmText => string.Format(CultureInfo.CurrentCulture, s_confirm, SelectedPackages.Count, Devices.ActiveDevice?.Title);

    protected override IReadOnlyList<string> SelectedPackages => Items.Where(i => i.IsChecked).Select(i => i.Package).ToList();

    protected override CompositeFormat StartLogFormat => s_startLog;

    protected override CompositeFormat SummaryFormat => s_summary;

    private DebloatList CurrentList => SelectedChoice?.List ?? SelectedBrand;

    protected override Task<PackageResult> ExecuteAsync(string serial, string package, CancellationToken cancellationToken)
        => Adb.UninstallAsync(serial, package, cancellationToken);

    protected override Task OnDeviceChangedAsync() => LoadInstalledAsync(force: false);

    protected override Task OnRunFinishedAsync() => LoadInstalledAsync(force: true);

    partial void OnSelectedChoiceChanged(PresetChoice value) => BuildItems();

    partial void OnSelectedBrandChanged(DebloatList value) => BuildItems();

    [RelayCommand]
    private void SelectRecommended()
    {
        foreach (var item in Items)
        {
            item.IsChecked = item.IsRecommended;
        }
    }

    [RelayCommand]
    private void SelectNone()
    {
        foreach (var item in Items)
        {
            item.IsChecked = false;
        }
    }

    private async Task LoadInstalledAsync(bool force)
    {
        var device = Devices.ActiveDevice;
        if (device is null)
        {
            _installed = null;
            _installedSerial = null;
            LoadError = null;
            BuildItems();
            return;
        }

        if (IsChecking || IsRunning || (!force && _installedSerial == device.Serial))
        {
            return;
        }

        IsChecking = true;
        LoadError = null;
        try
        {
            var packages = await Adb.ListPackagesAsync(device.Serial).ConfigureAwait(true);
            _installed = packages.ToHashSet(StringComparer.Ordinal);
            _installedSerial = device.Serial;
        }
        catch (AdbException ex)
        {
            _logger.LogWarning(ex, "Package list failed");
            LoadError = UserError.From(Strings.ProLoadFailed, ex);
            _installed = null;
        }
        finally
        {
            IsChecking = false;
        }

        BuildItems();
    }

    /// <summary>Recommended packages start ticked, optional ones don't. A new list or device starts fresh.</summary>
    private void BuildItems()
    {
        if (SelectedChoice is null || SelectedBrand is null)
        {
            return;
        }

        var list = CurrentList;
        var all = list.Packages
            .Select(p => new PackageItemViewModel(p.Id, OnItemChanged, p.Risk == PackageRisk.Recommended))
            .ToList();
        if (_installed is null)
        {
            Items = all;
            MissingItems = [];
        }
        else
        {
            Items = all.Where(i => _installed.Contains(i.Package)).ToList();
            MissingItems = all.Where(i => !_installed.Contains(i.Package)).ToList();
        }

        OnPropertyChanged(nameof(PreviewText));
        OnPropertyChanged(nameof(MissingText));
        OnPropertyChanged(nameof(HasMissing));
        OnPropertyChanged(nameof(IsNothingOnDevice));
        OnItemChanged();
    }

    private void OnItemChanged()
    {
        OnPropertyChanged(nameof(SelectedText));
        OnSelectionChanged();
    }
}
