namespace CleanDroid.App;

/// <summary>Well-known folders. App data stays in LocalAppData and survives uninstalling.</summary>
internal static class AppPaths
{
    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CleanDroid");

    public static string LogDirectory { get; } = Path.Combine(DataDirectory, "logs");

    /// <summary>Bundled adb (build/PlatformTools.targets).</summary>
    public static string AdbPath { get; } = Path.Combine(AppContext.BaseDirectory, "platform-tools", "adb.exe");
}
