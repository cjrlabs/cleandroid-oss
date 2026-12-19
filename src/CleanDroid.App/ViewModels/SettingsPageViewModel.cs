using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using CleanDroid.App.Resources;
using CleanDroid.App.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace CleanDroid.App.ViewModels;

/// <summary>One entry of a settings ComboBox.</summary>
public sealed record SettingChoice(string Key, string Label);

public sealed partial class SettingsPageViewModel : PageViewModel
{
    private const string SystemKey = "system";

    private static readonly CompositeFormat s_systemLanguage = CompositeFormat.Parse(Strings.SettingsLanguageSystemFormat);
    private static readonly CompositeFormat s_version = CompositeFormat.Parse(Strings.SettingsVersionFormat);
    private static readonly CompositeFormat s_adbVersion = CompositeFormat.Parse(Strings.SettingsAdbVersionFormat);

    private readonly ILogger<SettingsPageViewModel> _logger;

    /// <summary>The language the UI was started in; changing it needs a restart.</summary>
    private readonly string? _startLanguage;

    public SettingsPageViewModel(AppSettings settings, UpdatesViewModel updates, ILogger<SettingsPageViewModel> logger)
    {
        Updates = updates;
        Settings = settings;
        _logger = logger;
        _startLanguage = settings.Language;

        Languages =
        [
            new(SystemKey, string.Format(CultureInfo.CurrentCulture, s_systemLanguage, LanguageName(Program.SystemUICulture))),
            new("en", "English"),
            new("de", "Deutsch"),
        ];
        Themes =
        [
            new(nameof(AppTheme.System), Strings.SettingsThemeSystem),
            new(nameof(AppTheme.Light), Strings.SettingsThemeLight),
            new(nameof(AppTheme.Dark), Strings.SettingsThemeDark),
        ];

        SelectedLanguage = Languages.First(l => l.Key == (settings.Language ?? SystemKey));
        SelectedTheme = Themes.First(t => t.Key == settings.Theme.ToString());

        // Informational version keeps the pre-release tag ("2.0.0-beta.1"); drop the "+commit" suffix.
        var assembly = typeof(SettingsPageViewModel).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        AppVersion = informational?.Split('+')[0] ?? assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        VersionText = string.Format(CultureInfo.CurrentCulture, s_version, AppVersion);
        AdbVersionText = string.Format(CultureInfo.CurrentCulture, s_adbVersion, ReadPlatformToolsVersion() ?? "?");
    }

    public AppSettings Settings { get; }

    public IReadOnlyList<SettingChoice> Languages { get; }

    public IReadOnlyList<SettingChoice> Themes { get; }

    public UpdatesViewModel Updates { get; }

    [ObservableProperty]
    public partial SettingChoice SelectedLanguage { get; set; }

    [ObservableProperty]
    public partial SettingChoice SelectedTheme { get; set; }

    public bool IsRestartNeeded => Settings.Language != _startLanguage;

    public string AppVersion { get; }

    public string VersionText { get; }

    public string AdbVersionText { get; }

    partial void OnSelectedLanguageChanged(SettingChoice value)
    {
        Settings.Language = value.Key == SystemKey ? null : value.Key;
        OnPropertyChanged(nameof(IsRestartNeeded));
    }

    partial void OnSelectedThemeChanged(SettingChoice value)
        => Settings.Theme = Enum.TryParse<AppTheme>(value.Key, out var theme) ? theme : AppTheme.System;

    [RelayCommand]
    private void Restart()
    {
        if (Environment.ProcessPath is not { } exe
            || Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false })?.Dispose();
            desktop.Shutdown();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            _logger.LogWarning(ex, "Restart failed");
        }
    }

    [RelayCommand]
    private void OpenLogFolder()
    {
        Directory.CreateDirectory(AppPaths.LogDirectory);
        Open(AppPaths.LogDirectory);
    }

    [RelayCommand]
    private void OpenLicenses() => Open(Path.Combine(AppContext.BaseDirectory, "THIRD-PARTY-NOTICES.txt"));

    /// <summary>The app's own license (GPL-3.0), shipped as LICENSE.txt next to the exe.</summary>
    [RelayCommand]
    private void OpenAppLicense() => Open(Path.Combine(AppContext.BaseDirectory, "LICENSE.txt"));

    [RelayCommand]
    private void OpenSourceCode() => Open(AppLinks.SourceRepository.AbsoluteUri);

    [RelayCommand]
    private void OpenWebsite() => Open(AppLinks.Website.AbsoluteUri);

    private void Open(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or FileNotFoundException)
        {
            // No path in the log: it contains the Windows user name.
            _logger.LogWarning(ex, "Opening a folder, file or link failed");
        }
    }

    /// <summary>"Pkg.Revision=37.0.3" from platform-tools\source.properties.</summary>
    private static string? ReadPlatformToolsVersion()
    {
        try
        {
            var file = Path.Combine(Path.GetDirectoryName(AppPaths.AdbPath)!, "source.properties");
            return File.Exists(file)
                ? File.ReadLines(file).FirstOrDefault(l => l.StartsWith("Pkg.Revision=", StringComparison.Ordinal))?["Pkg.Revision=".Length..].Trim()
                : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>"Deutsch" rather than "Deutsch (Deutschland)": the region doesn't change our texts.</summary>
    private static string LanguageName(CultureInfo culture)
    {
        var neutral = culture.IsNeutralCulture || culture.Parent == CultureInfo.InvariantCulture ? culture : culture.Parent;
        var name = neutral.NativeName;
        return name.Length > 0 ? char.ToUpper(name[0], neutral) + name[1..] : name;
    }
}
