using CleanDroid.Core.Adb;
using CleanDroid.Core.Debloat;

namespace CleanDroid.Core.Tests;

public class PackageBatchTests
{
    [Fact]
    public async Task Every_package_is_tried_and_counted()
    {
        var calls = new List<string>();
        var reported = new List<PackageResult>();

        var summary = await PackageBatch.RunAsync(["com.a", "com.gone", "com.throws", "com.bad", "com.sys", "com.b"], (p, _) =>
        {
            calls.Add(p);
            return p switch
            {
                "com.gone" => Task.FromResult(new PackageResult(p, PackageOutcome.Skipped, "not installed for 0")),
                "com.throws" => throw new AdbException("device offline"),
                "com.sys" => Task.FromResult(new PackageResult(p, PackageOutcome.Disabled, "Disabled")),
                "com.bad" => Task.FromResult(new PackageResult(p, PackageOutcome.Failed, "Failure")),
                _ => Task.FromResult(new PackageResult(p, PackageOutcome.Done, "Success")),
            };
        }, new SyncProgress(reported.Add), TestContext.Current.CancellationToken);

        Assert.Equal(new BatchSummary(Done: 2, Disabled: 1, Skipped: 1, Failed: 2, Cancelled: false), summary);
        Assert.Equal(6, reported.Count);
        Assert.Equal(["com.a", "com.gone", "com.throws", "com.bad", "com.sys", "com.b"], calls);
    }

    [Fact]
    public async Task Cancelling_stops_before_the_next_package()
    {
        using var cts = new CancellationTokenSource();
        var calls = new List<string>();

        var summary = await PackageBatch.RunAsync(["com.a", "com.b"], (p, _) =>
        {
            calls.Add(p);
            cts.Cancel();
            return Task.FromResult(new PackageResult(p, PackageOutcome.Done, "Success"));
        }, null, cts.Token);

        Assert.True(summary.Cancelled);
        Assert.Equal(1, summary.Done);
        Assert.Equal(["com.a"], calls);
    }

    private sealed class SyncProgress(Action<PackageResult> report) : IProgress<PackageResult>
    {
        public void Report(PackageResult value) => report(value);
    }
}
