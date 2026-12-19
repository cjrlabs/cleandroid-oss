using CleanDroid.App.Resources;
using CleanDroid.Core.Debloat;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CleanDroid.App.ViewModels;

/// <summary>
/// One package row (EasyDebloat preview, ProDebloat, Restore): the name people know from the catalog, how safe
/// removing it is, and what that means. Unknown packages show their package name only.
/// </summary>
public sealed partial class PackageItemViewModel : ViewModelBase
{
    private readonly Action? _changed;

    public PackageItemViewModel(string package, Action? changed, bool isChecked = false)
    {
        Package = package;
        Info = PackageCatalog.Find(package);
        _changed = changed;
        IsChecked = isChecked;
    }

    public string Package { get; }

    public PackageInfo? Info { get; }

    /// <summary>"Google Photos", or the package name when the catalog doesn't know it.</summary>
    public string Title => Info?.Name ?? Package;

    /// <summary>Shows the package name as a second line (only when there is a friendly name above it).</summary>
    public bool HasName => Info is not null;

    public string? Note => Info?.Note;

    public bool HasNote => !string.IsNullOrEmpty(Note);

    public bool IsRecommended => Info?.Risk == PackageRisk.Recommended;

    public bool IsOptional => Info?.Risk == PackageRisk.Optional;

    public bool IsRisky => Info?.Risk == PackageRisk.Risky;

    public string? RiskText => Info?.Risk switch
    {
        PackageRisk.Recommended => Strings.RiskRecommended,
        PackageRisk.Optional => Strings.RiskOptional,
        PackageRisk.Risky => Strings.RiskRisky,
        _ => null,
    };

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    partial void OnIsCheckedChanged(bool value) => _changed?.Invoke();
}
