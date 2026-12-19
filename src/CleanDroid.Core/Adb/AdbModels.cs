namespace CleanDroid.Core.Adb;

/// <summary>Connection state as reported by <c>adb devices</c>.</summary>
public enum AdbDeviceState
{
    /// <summary>Connected and authorized: commands work.</summary>
    Ready,

    /// <summary>The "Allow USB debugging?" prompt on the device has not been accepted yet.</summary>
    Unauthorized,

    /// <summary>Known to adb but not responding (cable, sleeping USB, adb server restart).</summary>
    Offline,

    /// <summary>Recovery, sideload, bootloader and other states we can't debloat in.</summary>
    Other,
}

/// <param name="Serial">adb serial, used with <c>-s</c>.</param>
/// <param name="State">Connection state.</param>
/// <param name="Model">Model from <c>adb devices -l</c> ("Pixel_8"), null if adb didn't report one.</param>
/// <param name="RawState">The state word adb printed ("device", "unauthorized", "recovery" …).</param>
public sealed record AdbDevice(string Serial, AdbDeviceState State, string? Model, string RawState)
{
    /// <summary>"Pixel 8", or the serial when the model is unknown.</summary>
    public string DisplayName => string.IsNullOrEmpty(Model) ? Serial : Model.Replace('_', ' ');
}

/// <summary>Output of one adb run.</summary>
public sealed record AdbResult(int ExitCode, string Output, string Error)
{
    public bool Succeeded => ExitCode == 0;

    /// <summary>stdout and stderr together, for the log console.</summary>
    public string Combined => string.IsNullOrWhiteSpace(Error) ? Output : $"{Output}{Error}";
}

public enum PackageOutcome
{
    /// <summary>Removed or restored.</summary>
    Done,

    /// <summary>
    /// Android 17+ refuses to remove system apps for one user without root. The app was disabled instead
    /// (<c>pm disable-user</c>): still installed, but hidden and never started.
    /// </summary>
    Disabled,

    /// <summary>Nothing to do: the package isn't on the device (remove) or was already there (restore).</summary>
    Skipped,

    Failed,
}

/// <param name="Package">Package name.</param>
/// <param name="Outcome">What happened.</param>
/// <param name="Message">adb's own answer ("Success", "Failure [DELETE_FAILED_INTERNAL_ERROR]" …).</param>
public sealed record PackageResult(string Package, PackageOutcome Outcome, string Message);

/// <summary>adb.exe could not be started or did not answer.</summary>
public sealed class AdbException : Exception
{
    public AdbException(string message)
        : base(message)
    {
    }

    public AdbException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public AdbException()
    {
    }
}
