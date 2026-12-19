using CleanDroid.Core.Adb;

namespace CleanDroid.Core.Tests;

public class AdbOutputParserTests
{
    [Fact]
    public void Devices_are_parsed_with_state_and_model()
    {
        const string output = """
            * daemon not running; starting now at tcp:5037
            * daemon started successfully
            List of devices attached
            1A2B3C4D               device usb:1-1 product:shiba model:Pixel_8 device:shiba transport_id:1
            emulator-5554          unauthorized transport_id:2
            R58M123                offline transport_id:3
            ZY22                   recovery usb:1-2 transport_id:4

            """;

        var devices = AdbOutputParser.ParseDevices(output);

        Assert.Equal(4, devices.Count);
        Assert.Equal(new AdbDevice("1A2B3C4D", AdbDeviceState.Ready, "Pixel_8", "device"), devices[0]);
        Assert.Equal("Pixel 8", devices[0].DisplayName);
        Assert.Equal(AdbDeviceState.Unauthorized, devices[1].State);
        Assert.Equal("emulator-5554", devices[1].DisplayName);
        Assert.Equal(AdbDeviceState.Offline, devices[2].State);
        Assert.Equal(AdbDeviceState.Other, devices[3].State);
    }

    [Fact]
    public void Multi_word_states_are_kept()
    {
        var devices = AdbOutputParser.ParseDevices("List of devices attached\nABC no permissions (user in plugdev group) usb:1-1\n");

        var device = Assert.Single(devices);
        Assert.Equal(AdbDeviceState.Other, device.State);
        Assert.StartsWith("no permissions", device.RawState, StringComparison.Ordinal);
    }

    [Fact]
    public void No_devices_gives_an_empty_list()
        => Assert.Empty(AdbOutputParser.ParseDevices("List of devices attached\r\n\r\n"));

    [Fact]
    public void Packages_are_sorted_and_deduplicated()
    {
        var packages = AdbOutputParser.ParsePackages("package:com.b\r\npackage:com.a\npackage:com.b\nnoise\npackage:bad;rm -rf\n");

        Assert.Equal(["com.a", "com.b"], packages);
    }

    [Theory]
    [InlineData("Success\n", PackageOutcome.Done)]
    [InlineData("Failure [not installed for 0]\n", PackageOutcome.Skipped)]
    [InlineData("Failure [DELETE_FAILED_INTERNAL_ERROR]\n", PackageOutcome.Skipped)]
    [InlineData("Failure [DELETE_FAILED_USER_RESTRICTED]\n", PackageOutcome.Failed)]
    public void Uninstall_answers_are_classified(string output, PackageOutcome expected)
        => Assert.Equal(expected, AdbOutputParser.ParseUninstall("com.x", new AdbResult(0, output, string.Empty)).Outcome);

    [Theory]
    [InlineData("Package com.x installed for user: 0\n", PackageOutcome.Done)]
    [InlineData("Error: Package com.x doesn't exist\n", PackageOutcome.Failed)]
    [InlineData("", PackageOutcome.Failed)]
    public void Restore_answers_are_classified(string output, PackageOutcome expected)
        => Assert.Equal(expected, AdbOutputParser.ParseRestore("com.x", new AdbResult(0, output, string.Empty)).Outcome);

    [Theory]
    [InlineData("Failure [only root can delete system app for a particular user]\n", true)]
    [InlineData("Failure [DELETE_FAILED_USER_RESTRICTED]\n", false)]
    public void Android_17_system_app_block_is_detected(string output, bool expected)
        => Assert.Equal(expected, AdbOutputParser.IsSystemAppRemovalBlocked(new AdbResult(1, output, string.Empty)));

    [Theory]
    [InlineData("Package com.x new state: disabled-user\n", "disabled", true)]
    [InlineData("Package com.x new state: enabled\n", "enabled", true)]
    [InlineData("Package com.x new state: disabled-user\n", "enabled", false)]
    [InlineData("Package com.x new state: enabled\n", "disabled", false)]
    [InlineData("Exception occurred while executing 'disable-user'", "disabled", false)]
    public void New_package_state_is_read(string output, string state, bool expected)
        => Assert.Equal(expected, AdbOutputParser.IsNewState(new AdbResult(0, output, string.Empty), state));

    [Theory]
    [InlineData("/system/bin/sh: cmd: not found", true)]
    [InlineData("Unknown command: install-existing", true)]
    [InlineData("Error: Package com.x doesn't exist", false)]
    public void Old_android_without_cmd_is_detected(string output, bool expected)
        => Assert.Equal(expected, AdbOutputParser.IsUnknownCommand(new AdbResult(0, output, string.Empty)));

    [Theory]
    [InlineData("com.google.android.apps.photos", true)]
    [InlineData("com.sec.android.app.SecSetupWizard", true)]
    [InlineData("com.a_b.c9", true)]
    [InlineData("", false)]
    [InlineData(".com", false)]
    [InlineData("com.a;reboot", false)]
    [InlineData("com.a b", false)]
    [InlineData("com.a$(id)", false)]
    public void Package_names_are_validated(string name, bool valid)
        => Assert.Equal(valid, AdbOutputParser.IsPackageName(name));
}
