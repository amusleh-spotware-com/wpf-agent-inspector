using System.Diagnostics;
using WpfAgentInspector.Server.Native;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.UnitTests;

public sealed class WatchedAppsTests
{
    [Fact]
    public async Task NotRunning_OfAWatchedProcess_TellsItsRealExitCodeCallAndOutput()
    {
        using var apps = new WatchedApps(TimeProvider.System);
        using var process = StartWaiting();
        var output = new LaunchOutput();

        apps.Watch(process.Id, "cmd");
        apps.Sent(process.Id, "get_tree");
        apps.Captures(process.Id, output);
        output.Add("bad config");
        await EndAsync(process);

        var error = await apps.NotRunningAsync(process.Id, TestContext.Current.CancellationToken);

        Assert.Equal("AttachFailed", error.Code);
        Assert.Matches(@"^pid " + PidOf(process) + @" \(cmd\) exited with exit code 7, \d+\.\d s after the attach; this server's last call before it: get_tree, \d+\.\d s earlier; the app's last output:\nbad config$", error.Message);
        Assert.StartsWith("start it again with launch path=<exe>", error.Remedy, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NotRunning_RightAfterAKill_WaitsForTheExitTimeWindowsHasNotRecordedYet()
    {
        using var apps = new WatchedApps(TimeProvider.System);
        using var process = StartWaiting();

        apps.Watch(process.Id, "cmd");
        apps.Sent(process.Id, "detach kill=true");
        process.Kill();

        Assert.Matches(@" exited with exit code -1, \d+\.\d s after the attach; this server's last call before it: detach kill=true, \d+\.\d s earlier$", (await apps.NotRunningAsync(process.Id, TestContext.Current.CancellationToken)).Message);
    }

    [Fact]
    public async Task ProcessEnd_ReadsTheCodeAndTheExitTimeWindowsRecorded()
    {
        using var process = StartWaiting();

        await EndAsync(process);

        Assert.Equal(new ProcessEnd(7, process.ExitTime), ProcessEnd.Read(process.SafeHandle));
    }

    [Fact]
    public async Task Lost_DuringACall_IsAgentLostWithTheSameExit()
    {
        using var apps = new WatchedApps(TimeProvider.System);
        using var process = StartWaiting();

        apps.Watch(process.Id, "cmd");
        await EndAsync(process);

        var error = await apps.LostAsync(process.Id, "wait_for element=#Done", TestContext.Current.CancellationToken);

        Assert.Equal("AgentLost", error.Code);
        Assert.Matches(@"^pid " + PidOf(process) + @" \(cmd\) exited with exit code 7, \d+\.\d s after the attach, before it answered wait_for element=#Done$", error.Message);
    }

    [Fact]
    public async Task NotRunning_OfAForgottenProcess_ClaimsNothingMore()
    {
        using var apps = new WatchedApps(TimeProvider.System);
        using var process = StartWaiting();

        apps.Watch(process.Id, "cmd");
        apps.Forget(process.Id);
        await EndAsync(process);

        Assert.Equal("pid " + PidOf(process) + " is not running", (await apps.NotRunningAsync(process.Id, TestContext.Current.CancellationToken)).Message);
        Assert.StartsWith("the connection to pid " + PidOf(process) + " closed", (await apps.LostAsync(process.Id, "get_tree", TestContext.Current.CancellationToken)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Latest_FindsTheLastWatchedAppOfAName_OrOfAny()
    {
        using var apps = new WatchedApps(TimeProvider.System);

        Assert.Null(apps.Latest(null));

        apps.Watch(int.MaxValue - 1, "Shop");
        apps.Watch(int.MaxValue - 2, "Shop");
        apps.Watch(int.MaxValue - 3, "Editor");

        Assert.Equal(int.MaxValue - 2, apps.Latest("shop.exe"));
        Assert.Equal(int.MaxValue - 3, apps.Latest(null));
        Assert.Null(apps.Latest("Sho"));
    }

    [Fact]
    public async Task Watch_BeyondItsCapacity_ForgetsTheOldestApp()
    {
        using var apps = new WatchedApps(TimeProvider.System);
        using var process = StartWaiting();

        apps.Watch(process.Id, "cmd");

        for (var other = 0; other < WatchedApps.Capacity; other++)
            apps.Watch(int.MaxValue - other, "other");

        await EndAsync(process);

        Assert.Equal("pid " + PidOf(process) + " is not running", (await apps.NotRunningAsync(process.Id, TestContext.Current.CancellationToken)).Message);
        Assert.Equal("pid 2147483647 is not running", (await apps.NotRunningAsync(int.MaxValue, TestContext.Current.CancellationToken)).Message);
    }

    private static Process StartWaiting() =>
        Process.Start(new ProcessStartInfo("cmd", "/d /c set /p answer=& exit 7") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true }) ?? throw new InvalidOperationException("cmd did not start");

    private static Task EndAsync(Process process)
    {
        process.StandardInput.Close();

        return process.WaitForExitAsync(TestContext.Current.CancellationToken);
    }

    private static string PidOf(Process process) => process.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
