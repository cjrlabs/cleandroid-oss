using System.Globalization;
using System.Text;
using CleanDroid.App.Resources;
using CleanDroid.Core.Adb;
using Microsoft.Extensions.Logging;

namespace CleanDroid.App.ViewModels;

/// <summary>ProDebloat: every installed package, picked one by one. Packages the catalog knows as risky are flagged.</summary>
public sealed class ProDebloatViewModel(IAdbClient adb, DevicesViewModel devices, OutputLog output, ILogger<ProDebloatViewModel> logger)
    : PackageListPageViewModel(adb, devices, output, logger)
{
    private static readonly CompositeFormat s_confirm = CompositeFormat.Parse(Strings.DebloatConfirmFormat);
    private static readonly CompositeFormat s_risky = CompositeFormat.Parse(Strings.ProRiskyWarningFormat);
    private static readonly CompositeFormat s_startLog = CompositeFormat.Parse(Strings.OutputStartFormat);
    private static readonly CompositeFormat s_summary = CompositeFormat.Parse(Strings.DebloatSummaryFormat);

    public override string ConfirmText => string.Format(CultureInfo.CurrentCulture, s_confirm, SelectedPackages.Count, Devices.ActiveDevice?.Title);

    public override string? ConfirmWarning
    {
        get
        {
            var risky = SelectedItems.Where(p => p.IsRisky).Select(p => p.Title).ToList();
            return risky.Count == 0 ? null : string.Format(CultureInfo.CurrentCulture, s_risky, risky.Count, string.Join(", ", risky));
        }
    }

    protected override string LoadFailedMessage => Strings.ProLoadFailed;

    protected override CompositeFormat StartLogFormat => s_startLog;

    protected override CompositeFormat SummaryFormat => s_summary;

    protected override Task<IReadOnlyList<string>> LoadPackagesAsync(string serial) => Adb.ListPackagesAsync(serial);

    protected override Task<PackageResult> ExecuteAsync(string serial, string package, CancellationToken cancellationToken)
        => Adb.UninstallAsync(serial, package, cancellationToken);
}
