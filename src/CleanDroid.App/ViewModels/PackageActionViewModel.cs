using System.Globalization;
using System.Text;
using CleanDroid.App.Resources;
using CleanDroid.Core.Adb;
using CleanDroid.Core.Debloat;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CleanDroid.App.ViewModels;

/// <summary>
/// Shared flow of EasyDebloat, ProDebloat and Restore: pick packages → confirm (when the operation changes the
/// device in a way the user may regret) → run one by one with progress → summary. Output goes to the shared console.
/// </summary>
public abstract partial class PackageActionViewModel : PageViewModel
{
    private static readonly CompositeFormat s_progressFormat = CompositeFormat.Parse(Strings.DebloatProgressFormat);
    private static readonly CompositeFormat s_disabledNote = CompositeFormat.Parse(Strings.DebloatDisabledNoteFormat);

    /// <summary>The running batch's token source (owned and disposed by <see cref="ConfirmAsync"/>).</summary>
    private CancellationTokenSource? _cancel;

    protected PackageActionViewModel(IAdbClient adb, DevicesViewModel devices, OutputLog output)
    {
        Adb = adb;
        Devices = devices;
        Output = output;
        Devices.ActiveDeviceChanged += (_, _) =>
        {
            IsConfirming = false;
            OnPropertyChanged(nameof(CanStart));
            if (IsVisible)
            {
                _ = OnDeviceChangedAsync();
            }
        };
    }

    public DevicesViewModel Devices { get; }

    public OutputLog Output { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanStart))]
    public partial bool IsConfirming { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanStart), nameof(ProgressText))]
    public partial bool IsRunning { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText))]
    public partial int Done { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText))]
    public partial int Total { get; private set; }

    [ObservableProperty]
    public partial string? Summary { get; private set; }

    public bool CanStart => Devices.HasActiveDevice && !IsRunning && !IsConfirming && SelectedPackages.Count > 0;

    public virtual string ConfirmText => string.Empty;

    /// <summary>Extra line in the confirmation, e.g. risky packages picked in ProDebloat.</summary>
    public virtual string? ConfirmWarning => null;

    public bool HasConfirmWarning => !string.IsNullOrEmpty(ConfirmWarning);

    public string ProgressText => string.Format(CultureInfo.CurrentCulture, s_progressFormat, Done, Total);

    protected IAdbClient Adb { get; }

    protected bool IsVisible { get; private set; }

    /// <summary>What "Start" would process right now.</summary>
    protected abstract IReadOnlyList<string> SelectedPackages { get; }

    /// <summary>False for operations that are easy to undo (restore).</summary>
    protected virtual bool NeedsConfirmation => true;

    /// <summary>"Removing {0} packages from {1} …"</summary>
    protected abstract CompositeFormat StartLogFormat { get; }

    /// <summary>"Done: {0} removed, {1} not installed, {2} failed."</summary>
    protected abstract CompositeFormat SummaryFormat { get; }

    public override void OnNavigatedTo()
    {
        IsVisible = true;
        _ = OnDeviceChangedAsync();
    }

    public override void OnNavigatedFrom()
    {
        IsVisible = false;
        IsConfirming = false;
    }

    /// <summary>The adb call for one package.</summary>
    protected abstract Task<PackageResult> ExecuteAsync(string serial, string package, CancellationToken cancellationToken);

    /// <summary>Page shown or device changed: (re)load what the page shows.</summary>
    protected virtual Task OnDeviceChangedAsync() => Task.CompletedTask;

    /// <summary>After a run, e.g. to reload the package list.</summary>
    protected virtual Task OnRunFinishedAsync() => Task.CompletedTask;

    /// <summary>Call when the selection changed.</summary>
    protected void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(ConfirmText));
        OnPropertyChanged(nameof(ConfirmWarning));
        OnPropertyChanged(nameof(HasConfirmWarning));
    }

    [RelayCommand]
    private async Task StartAsync()
    {
        if (!CanStart)
        {
            return;
        }

        Summary = null;
        if (NeedsConfirmation)
        {
            OnSelectionChanged();
            IsConfirming = true;
        }
        else
        {
            await RunAsync().ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void CancelConfirm() => IsConfirming = false;

    [RelayCommand]
    private Task ConfirmAsync()
    {
        if (!IsConfirming)
        {
            return Task.CompletedTask;
        }

        IsConfirming = false;
        return RunAsync();
    }

    [RelayCommand]
    private void Cancel() => _cancel?.Cancel();

    private async Task RunAsync()
    {
        if (Devices.ActiveDevice is not { } device)
        {
            return;
        }

        var packages = SelectedPackages.ToList();
        IsRunning = true;
        Done = 0;
        Total = packages.Count;
        Summary = null;
        using var cancel = new CancellationTokenSource();
        _cancel = cancel;
        Output.Append(string.Format(CultureInfo.CurrentCulture, StartLogFormat, packages.Count, device.Title));

        var progress = new Progress<PackageResult>(r =>
        {
            Done++;
            Output.Append($"{r.Package}: {r.Message}");
        });

        try
        {
            var serial = device.Serial;
            var result = await Task.Run(() => PackageBatch.RunAsync(packages, (p, ct) => ExecuteAsync(serial, p, ct), progress, cancel.Token)).ConfigureAwait(true);
            Summary = string.Format(CultureInfo.CurrentCulture, SummaryFormat, result.Done, result.Skipped, result.Failed)
                + (result.Disabled > 0 ? " " + string.Format(CultureInfo.CurrentCulture, s_disabledNote, result.Disabled) : string.Empty)
                + (result.Cancelled ? " " + Strings.DebloatCancelled : string.Empty);
            Output.Append(Summary);
        }
        finally
        {
            _cancel = null;
            IsRunning = false;
        }

        await OnRunFinishedAsync().ConfigureAwait(true);
    }
}
