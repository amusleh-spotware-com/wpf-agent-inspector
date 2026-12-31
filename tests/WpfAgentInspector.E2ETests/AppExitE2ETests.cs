using System.Diagnostics;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class AppExitE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task GetTree_OfALaunchedAppThatShutItselfDown_TellsTheCodeTheLastCallAndTheOutput()
    {
        using var process = await LaunchAsync();
        var app = PidOf(process);

        await apps.CallAsync("invoke_method", Args.Of(("app", app), ("method", "FailLater")));
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        var answer = await apps.CallAsync("get_tree", Args.Of(("app", app)));
        var repeated = await apps.CallAsync("attach", Args.Of(("app", app)));

        Assert.Matches("^ERROR (AttachFailed|AgentLost): pid " + app + @" \(WpfAgentInspector\.Sample\.Net11\) exited with exit code 7, \d+\.\d s after the attach", answer);
        Assert.Matches("^ERROR AttachFailed: pid " + app + @" .* exited with exit code 7, \d+\.\d s after the attach; this server's last call before it: invoke_method method=FailLater, \d+\.\d s earlier; the app's last output:\nsimulated late failure\nremedy: start it again with launch", repeated);
    }

    [Fact]
    public async Task WaitFor_WhileTheAppIsEnded_SaysItExitedBeforeItAnswered()
    {
        using var process = await LaunchAsync();
        var app = PidOf(process);
        var waiting = apps.CallAsync("wait_for", Args.Of(("app", app), ("element", "#NoSuchElement"), ("timeoutMs", 60000)));

        await Task.Delay(1000, TestContext.Current.CancellationToken);
        process.Kill();

        Assert.Matches("^ERROR AgentLost: pid " + app + @" .* exited with exit code -1, \d+\.\d s after the attach, before it answered wait_for element=#NoSuchElement\nremedy: ", await waiting);
    }

    [Fact]
    public async Task GetTree_AfterDetachKill_NamesTheDetachThatEndedTheApp()
    {
        using var process = await LaunchAsync();
        var app = PidOf(process);

        await apps.CallAsync("detach", Args.Of(("app", app), ("kill", true)));
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.Contains("; this server's last call before it: detach kill=true, ", await apps.CallAsync("get_tree", Args.Of(("app", app))), StringComparison.Ordinal);
    }

    private async Task<Process> LaunchAsync() =>
        Process.GetProcessById(AppsFixture.Pid(await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11"))))));

    private static string PidOf(Process process) => process.Id.ToString(CultureInfo.InvariantCulture);
}
