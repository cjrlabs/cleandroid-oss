using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;

namespace CleanDroid.Core.Adb;

public interface IAdbClient
{
    Task<IReadOnlyList<AdbDevice>> GetDevicesAsync(CancellationToken cancellationToken = default);

    /// <summary>All packages installed and enabled for user 0, sorted. Disabled apps count as removed.</summary>
    Task<IReadOnlyList<string>> ListPackagesAsync(string serial, CancellationToken cancellationToken = default);

    /// <summary>
    /// Packages that are on the device but removed or disabled for user 0, e.g. by CleanDroid. These can be restored.
    /// </summary>
    Task<IReadOnlyList<string>> ListRemovedPackagesAsync(string serial, CancellationToken cancellationToken = default);

    /// <summary>
    /// <c>pm uninstall --user 0</c>: removes the app for the main user. A factory reset brings it back. Where Android
    /// refuses that for system apps (Android 17+ without root), the app is disabled instead.
    /// </summary>
    Task<PackageResult> UninstallAsync(string serial, string package, CancellationToken cancellationToken = default);

    /// <summary>
    /// <c>cmd package install-existing --user 0</c> brings a removed app back from the device's own copy, then
    /// <c>pm enable</c> switches a disabled one back on.
    /// </summary>
    Task<PackageResult> RestoreAsync(string serial, string package, CancellationToken cancellationToken = default);

    /// <summary>Stops the adb server, so our adb.exe isn't locked (app exit, update, uninstall).</summary>
    Task KillServerAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Runs the bundled adb.exe as a child process. Every argument goes through <see cref="ProcessStartInfo.ArgumentList"/>
/// (no command line building), and package names are validated before they reach <c>adb shell</c>.
/// </summary>
public sealed partial class AdbClient : IAdbClient
{
    private static readonly TimeSpan s_shortTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan s_longTimeout = TimeSpan.FromSeconds(90);

    /// <summary>
    /// When adb starts its server, the server can inherit our output pipes and keep them open. We stop reading
    /// this long after adb itself exited instead of waiting for the server to quit.
    /// </summary>
    private static readonly TimeSpan s_drainGrace = TimeSpan.FromSeconds(2);

    private readonly ILogger<AdbClient> _logger;

    public AdbClient(string adbPath, ILogger<AdbClient> logger)
    {
        AdbPath = adbPath;
        _logger = logger;
    }

    public string AdbPath { get; }

    public bool IsAvailable => File.Exists(AdbPath);

    public async Task<IReadOnlyList<AdbDevice>> GetDevicesAsync(CancellationToken cancellationToken = default)
    {
        var result = await RunAsync(["devices", "-l"], s_shortTimeout, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throw new AdbException(result.Combined.Trim());
        }

        return AdbOutputParser.ParseDevices(result.Output);
    }

    public async Task<IReadOnlyList<string>> ListPackagesAsync(string serial, CancellationToken cancellationToken = default)
    {
        var result = await RunAsync(["-s", serial, "shell", "pm", "list", "packages", "-e", "--user", "0"], s_longTimeout, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throw new AdbException(result.Combined.Trim());
        }

        return AdbOutputParser.ParsePackages(result.Output);
    }

    public async Task<IReadOnlyList<string>> ListRemovedPackagesAsync(string serial, CancellationToken cancellationToken = default)
    {
        // -u also lists packages that were uninstalled for the user but are still on the system image.
        var all = await RunAsync(["-s", serial, "shell", "pm", "list", "packages", "-u", "--user", "0"], s_longTimeout, cancellationToken).ConfigureAwait(false);
        if (!all.Succeeded)
        {
            throw new AdbException(all.Combined.Trim());
        }

        var installed = (await ListPackagesAsync(serial, cancellationToken).ConfigureAwait(false)).ToHashSet(StringComparer.Ordinal);
        return AdbOutputParser.ParsePackages(all.Output).Where(p => !installed.Contains(p)).ToList();
    }

    public async Task<PackageResult> UninstallAsync(string serial, string package, CancellationToken cancellationToken = default)
    {
        if (!AdbOutputParser.IsPackageName(package))
        {
            return new PackageResult(package, PackageOutcome.Failed, "Invalid package name");
        }

        var result = await RunAsync(["-s", serial, "shell", "pm", "uninstall", "--user", "0", package], s_shortTimeout, cancellationToken).ConfigureAwait(false);
        var parsed = AdbOutputParser.ParseUninstall(package, result);
        if (AdbOutputParser.IsSystemAppRemovalBlocked(result))
        {
            var disable = await RunAsync(["-s", serial, "shell", "pm", "disable-user", "--user", "0", package], s_shortTimeout, cancellationToken).ConfigureAwait(false);
            parsed = AdbOutputParser.IsNewState(disable, "disabled")
                ? new PackageResult(package, PackageOutcome.Disabled, "Disabled (Android doesn't allow removing this system app without root)")
                : new PackageResult(package, PackageOutcome.Failed, $"{result.Combined.Trim()} / {disable.Combined.Trim()}");
        }

        LogPackage("Uninstall", package, parsed.Outcome);
        return parsed;
    }

    public async Task<PackageResult> RestoreAsync(string serial, string package, CancellationToken cancellationToken = default)
    {
        if (!AdbOutputParser.IsPackageName(package))
        {
            return new PackageResult(package, PackageOutcome.Failed, "Invalid package name");
        }

        var result = await RunAsync(["-s", serial, "shell", "cmd", "package", "install-existing", "--user", "0", package], s_shortTimeout, cancellationToken).ConfigureAwait(false);
        if (AdbOutputParser.IsUnknownCommand(result))
        {
            // Android 7 and older: no "cmd", but pm knows install-existing.
            result = await RunAsync(["-s", serial, "shell", "pm", "install-existing", "--user", "0", package], s_shortTimeout, cancellationToken).ConfigureAwait(false);
        }

        var parsed = AdbOutputParser.ParseRestore(package, result);

        // Disabled instead of removed (Android 17+), or disabled by hand: switch it back on.
        var enable = await RunAsync(["-s", serial, "shell", "pm", "enable", "--user", "0", package], s_shortTimeout, cancellationToken).ConfigureAwait(false);
        if (AdbOutputParser.IsNewState(enable, "enabled") && parsed.Outcome != PackageOutcome.Done)
        {
            parsed = new PackageResult(package, PackageOutcome.Done, enable.Combined.Trim());
        }

        LogPackage("Restore", package, parsed.Outcome);
        return parsed;
    }

    public async Task KillServerAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            return;
        }

        try
        {
            await RunAsync(["kill-server"], s_shortTimeout, cancellationToken).ConfigureAwait(false);
        }
        catch (AdbException ex)
        {
            _logger.LogDebug(ex, "adb kill-server failed");
        }
    }

    internal async Task<AdbResult> RunAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (!IsAvailable)
        {
            throw new AdbException("adb.exe is missing next to the application.");
        }

        var info = new ProcessStartInfo(AdbPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Path.GetDirectoryName(AdbPath)!,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        // The adb server we start inherits this. Without mDNS (wireless debugging discovery, which we don't use)
        // it only listens on localhost, so Windows Firewall never asks the user about adb.
        info.Environment["ADB_MDNS"] = "0";

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        using var process = new Process { StartInfo = info };
        try
        {
            process.Start();
        }
        catch (Win32Exception ex)
        {
            throw new AdbException("adb.exe could not be started.", ex);
        }

        var stdout = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderr = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            await process.WaitForExitAsync(timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            throw new AdbException($"adb {arguments[0]} did not answer within {timeout.TotalSeconds:0} s.");
        }

        await Task.WhenAny(Task.WhenAll(stdout, stderr), Task.Delay(s_drainGrace, CancellationToken.None)).ConfigureAwait(false);
        var output = stdout.IsCompletedSuccessfully ? stdout.Result : string.Empty;
        var error = stderr.IsCompletedSuccessfully ? stderr.Result : string.Empty;
        return new AdbResult(process.ExitCode, output, error);
    }

    private void TryKill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            _logger.LogDebug(ex, "adb process could not be killed");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Operation} {Package}: {Outcome}")]
    private partial void LogPackage(string operation, string package, PackageOutcome outcome);
}
