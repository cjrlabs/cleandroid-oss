using CleanDroid.Core.Adb;

namespace CleanDroid.Core.Debloat;

public sealed record BatchSummary(int Done, int Disabled, int Skipped, int Failed, bool Cancelled);

/// <summary>
/// Runs one adb operation (remove, restore) package by package, so one failure never stops the rest and progress
/// is visible.
/// </summary>
public static class PackageBatch
{
    /// <param name="packages">Packages to process.</param>
    /// <param name="operation">The adb call for one package.</param>
    /// <param name="progress">Called after every package.</param>
    /// <param name="cancellationToken">Stops after the package that is running.</param>
    public static async Task<BatchSummary> RunAsync(IReadOnlyList<string> packages,
        Func<string, CancellationToken, Task<PackageResult>> operation, IProgress<PackageResult>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(packages);
        ArgumentNullException.ThrowIfNull(operation);

        int done = 0, disabled = 0, skipped = 0, failed = 0;
        foreach (var package in packages)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return new BatchSummary(done, disabled, skipped, failed, Cancelled: true);
            }

            PackageResult result;
            try
            {
                result = await operation(package, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return new BatchSummary(done, disabled, skipped, failed, Cancelled: true);
            }
            catch (AdbException ex)
            {
                result = new PackageResult(package, PackageOutcome.Failed, ex.Message);
            }

            switch (result.Outcome)
            {
                case PackageOutcome.Done:
                    done++;
                    break;
                case PackageOutcome.Disabled:
                    disabled++;
                    break;
                case PackageOutcome.Skipped:
                    skipped++;
                    break;
                default:
                    failed++;
                    break;
            }

            progress?.Report(result);
        }

        return new BatchSummary(done, disabled, skipped, failed, Cancelled: false);
    }
}
