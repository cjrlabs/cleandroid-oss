namespace CleanDroid.Core.Adb;

/// <summary>Parses adb's text output. Pure functions, so they can be tested without a device.</summary>
public static class AdbOutputParser
{
    private static readonly char[] s_lineBreaks = ['\r', '\n'];
    private static readonly char[] s_whitespace = [' ', '\t'];

    /// <summary>
    /// <c>adb devices -l</c>:
    /// <code>
    /// List of devices attached
    /// 1A2B3C4D       device usb:1-1 product:shiba model:Pixel_8 device:shiba transport_id:1
    /// emulator-5554  unauthorized transport_id:2
    /// </code>
    /// Daemon start messages ("* daemon not running; starting now …") are skipped.
    /// </summary>
    public static IReadOnlyList<AdbDevice> ParseDevices(string output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var devices = new List<AdbDevice>();
        foreach (var rawLine in output.Split(s_lineBreaks, StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('*') || line.StartsWith("List of devices", StringComparison.Ordinal))
            {
                continue;
            }

            var parts = line.Split(s_whitespace, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                continue;
            }

            // "no permissions (...)" spans several words; everything after the serial up to the first key:value.
            var stateWords = parts.Skip(1).TakeWhile(p => !p.Contains(':', StringComparison.Ordinal)).ToArray();
            var rawState = stateWords.Length > 0 ? string.Join(' ', stateWords) : parts[1];
            var model = parts.FirstOrDefault(p => p.StartsWith("model:", StringComparison.Ordinal))?["model:".Length..];

            devices.Add(new AdbDevice(parts[0], MapState(rawState), string.IsNullOrEmpty(model) ? null : model, rawState));
        }

        return devices;
    }

    /// <summary><c>pm list packages</c>: one "package:com.example" per line. Sorted, without duplicates.</summary>
    public static IReadOnlyList<string> ParsePackages(string output)
    {
        ArgumentNullException.ThrowIfNull(output);
        return output.Split(s_lineBreaks, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => l.StartsWith("package:", StringComparison.Ordinal))
            .Select(l => l["package:".Length..].Trim())
            .Where(IsPackageName)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary><c>pm uninstall --user 0 &lt;pkg&gt;</c> prints "Success" or "Failure [reason]".</summary>
    public static PackageResult ParseUninstall(string package, AdbResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var text = result.Combined.Trim();
        if (text.Contains("Success", StringComparison.Ordinal))
        {
            return new PackageResult(package, PackageOutcome.Done, "Success");
        }

        // Android answers "not installed for 0" (newer) or DELETE_FAILED_INTERNAL_ERROR (older) for missing packages.
        if (text.Contains("not installed for", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Unknown package", StringComparison.OrdinalIgnoreCase)
            || text.Contains("DELETE_FAILED_INTERNAL_ERROR", StringComparison.Ordinal))
        {
            return new PackageResult(package, PackageOutcome.Skipped, text);
        }

        return new PackageResult(package, PackageOutcome.Failed, text.Length > 0 ? text : $"exit code {result.ExitCode}");
    }

    /// <summary>Android 17+: <c>Failure [only root can delete system app for a particular user]</c>.</summary>
    public static bool IsSystemAppRemovalBlocked(AdbResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Combined.Contains("only root can delete system app", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// <c>pm disable-user</c> / <c>pm enable</c> print "Package com.x new state: disabled-user" / "… enabled".
    /// <paramref name="state"/> is the state's first word ("disabled" matches "disabled-user").
    /// </summary>
    public static bool IsNewState(AdbResult result, string state)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(state);
        const string Marker = "new state:";
        var text = result.Combined;
        var at = text.IndexOf(Marker, StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            return false;
        }

        var value = text[(at + Marker.Length)..].Trim().Split('-', ' ', '\r', '\n')[0];
        return value.Equals(state, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// <c>cmd package install-existing</c> prints "Package com.x installed for user: 0" on success, and
    /// "Package com.x doesn't exist" (or a NameNotFoundException) when the device has no copy of it.
    /// </summary>
    public static PackageResult ParseRestore(string package, AdbResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var text = result.Combined.Trim();
        if (text.Contains("installed for user", StringComparison.OrdinalIgnoreCase))
        {
            return new PackageResult(package, PackageOutcome.Done, text);
        }

        return new PackageResult(package, PackageOutcome.Failed, text.Length > 0 ? text : $"exit code {result.ExitCode}");
    }

    /// <summary>The device's pm doesn't know the command (very old Android).</summary>
    internal static bool IsUnknownCommand(AdbResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var text = result.Combined;
        return text.Contains("Unknown command", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Can't find service", StringComparison.OrdinalIgnoreCase)
            || text.Contains("cmd: not found", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Java package names only (letters, digits, '_' and '.'). Everything we pass to <c>adb shell</c> goes through
    /// this check, so a crafted name can never inject shell syntax on the device.
    /// </summary>
    public static bool IsPackageName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 255 || name[0] == '.' || name[^1] == '.')
        {
            return false;
        }

        foreach (var c in name)
        {
            if (!(char.IsAsciiLetterOrDigit(c) || c is '_' or '.'))
            {
                return false;
            }
        }

        return true;
    }

    private static AdbDeviceState MapState(string state) => state switch
    {
        "device" => AdbDeviceState.Ready,
        "unauthorized" => AdbDeviceState.Unauthorized,
        "offline" or "connecting" or "authorizing" => AdbDeviceState.Offline,
        _ => AdbDeviceState.Other,
    };
}
