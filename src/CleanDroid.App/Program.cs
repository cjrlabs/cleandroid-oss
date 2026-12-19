using System.Globalization;
using Avalonia;
using CleanDroid.App.Settings;
using CleanDroid.App.ViewModels;
using CleanDroid.App.Views;
using CleanDroid.Core.Adb;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Velopack;

namespace CleanDroid.App;

internal static class Program
{
    /// <summary>The Windows display language, before a language from the settings replaces it.</summary>
    internal static CultureInfo SystemUICulture { get; private set; } = CultureInfo.InvariantCulture;

    [STAThread]
    public static int Main(string[] args)
    {
        // Velopack's install/update/uninstall hooks run (and exit) here, before anything else.
        // A running adb server would lock platform-tools\adb.exe, so it is stopped before files are replaced.
        VelopackApp.Build()
            .OnBeforeUpdateFastCallback(_ => StopAdbServer())
            .OnBeforeUninstallFastCallback(_ => StopAdbServer())
            .SetArgs(args)
            .Run();

        SystemUICulture = CultureInfo.CurrentUICulture;
        ApplyLanguage(AppSettings.ReadLanguage(Path.Combine(AppPaths.DataDirectory, "settings.json")));

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            // The host logs its content root at start; that path contains the Windows user name.
            .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
            .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
            .WriteTo.File(
                Path.Combine(AppPaths.LogDirectory, "cleandroid-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                formatProvider: CultureInfo.InvariantCulture)
            .CreateLogger();

        try
        {
            using var host = CreateHost(args);
            host.Start();

            var exitCode = BuildAvaloniaApp(host.Services).StartWithClassicDesktopLifetime(args);

            // Don't leave our adb server running after the window closed (it would lock the install folder).
            host.Services.GetRequiredService<IAdbClient>().KillServerAsync().GetAwaiter().GetResult();
            host.StopAsync().GetAwaiter().GetResult();
            return exitCode;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Unhandled exception, terminating");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    /// <summary>
    /// Only the UI language changes; dates and numbers keep following the Windows region settings.
    /// Runs before any string is read, so cached formats are in the right language.
    /// </summary>
    private static void ApplyLanguage(string? language)
    {
        if (language is null)
        {
            return;
        }

        var culture = CultureInfo.GetCultureInfo(language);
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    private static void StopAdbServer()
    {
        try
        {
            using var loggerFactory = LoggerFactory.Create(_ => { });
            new AdbClient(AppPaths.AdbPath, loggerFactory.CreateLogger<AdbClient>()).KillServerAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is AdbException or IOException or InvalidOperationException)
        {
            // Best effort: Velopack retries locked files and reports them itself.
        }
    }

    private static IHost CreateHost(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddSerilog();

        builder.Services.AddSingleton<IAdbClient>(sp => new AdbClient(AppPaths.AdbPath, sp.GetRequiredService<ILogger<AdbClient>>()));

        builder.Services.AddSingleton<AppSettings>();
        builder.Services.AddSingleton<OutputLog>();
        builder.Services.AddSingleton<UpdatesViewModel>();
        builder.Services.AddSingleton<DevicesViewModel>();
        builder.Services.AddSingleton<EasyDebloatViewModel>();
        builder.Services.AddSingleton<ProDebloatViewModel>();
        builder.Services.AddSingleton<RestoreViewModel>();
        builder.Services.AddSingleton<SettingsPageViewModel>();
        builder.Services.AddSingleton<MainWindowViewModel>();
        builder.Services.AddSingleton<MainWindow>();

        return builder.Build();
    }

    private static AppBuilder BuildAvaloniaApp(IServiceProvider services)
        => AppBuilder.Configure(() => new App(services))
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    // Used by the Avalonia previewer only.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
