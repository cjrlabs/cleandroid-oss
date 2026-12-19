using System.Text;
using CleanDroid.App.Resources;
using CleanDroid.Core.Adb;
using Microsoft.Extensions.Logging;

namespace CleanDroid.App.ViewModels;

/// <summary>
/// Restore: apps removed for user 0 (by CleanDroid or any other tool), read from the device itself, so nothing has
/// to be remembered on the PC. Restoring is easy to undo, so it needs no confirmation.
/// </summary>
public sealed class RestoreViewModel(IAdbClient adb, DevicesViewModel devices, OutputLog output, ILogger<RestoreViewModel> logger)
    : PackageListPageViewModel(adb, devices, output, logger)
{
    private static readonly CompositeFormat s_startLog = CompositeFormat.Parse(Strings.RestoreLogFormat);
    private static readonly CompositeFormat s_summary = CompositeFormat.Parse(Strings.RestoreSummaryFormat);

    protected override bool NeedsConfirmation => false;

    protected override string LoadFailedMessage => Strings.RestoreLoadFailed;

    protected override CompositeFormat StartLogFormat => s_startLog;

    protected override CompositeFormat SummaryFormat => s_summary;

    protected override Task<IReadOnlyList<string>> LoadPackagesAsync(string serial) => Adb.ListRemovedPackagesAsync(serial);

    protected override Task<PackageResult> ExecuteAsync(string serial, string package, CancellationToken cancellationToken)
        => Adb.RestoreAsync(serial, package, cancellationToken);
}
