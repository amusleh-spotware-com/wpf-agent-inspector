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

    [Fact]
    public async Task Dialogs_BeforeTheExit_IsNamedAsTheLastCall()
    {
        using var process = await LaunchAsync();
        var app = PidOf(process);

        await apps.CallAsync("invoke_method", Args.Of(("app", app), ("method", "FailLater")));
        await apps.CallAsync("dialogs", Args.Of(("app", app)));
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.Matches("^ERROR AttachFailed: pid " + app + " .* exited with exit code 7, ", await apps.CallAsync("dialogs", Args.Of(("app", app))));
        Assert.Contains("; this server's last call before it: dialogs, ", await apps.CallAsync("attach", Args.Of(("app", app))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetTree_ByTheNameOfTheOnlyAppThatExited_ExplainsTheExitToo()
    {
        var environment = ServerProcess.IsolatedEnvironment();
        await using var server = await ServerProcess.StartAsync(environment, TestContext.Current.CancellationToken);
        var copy = Repository.IsolatedDirectory("renamed-sample");
        var original = Path.GetDirectoryName(Repository.Sample("Net48")) ?? string.Empty;
        var executable = Path.Combine(copy, "ExitProbe.exe");

        foreach (var file in Directory.EnumerateFiles(original))
            File.Copy(file, Path.Combine(copy, Path.GetFileName(file).Replace("WpfAgentInspector.Sample.Net48.exe", "ExitProbe.exe", StringComparison.Ordinal)), overwrite: true);

        var launched = AppsFixture.Pid(await server.CallAsync("launch", Args.Of(("path", executable)), TestContext.Current.CancellationToken));

        AppsFixture.KillQuietly(launched);

        Assert.Matches("^ERROR (AttachFailed|AgentLost): pid " + launched.ToString(CultureInfo.InvariantCulture) + @" \(ExitProbe\) exited with exit code -1, ", await server.CallAsync("get_tree", Args.Of(("app", "ExitProbe")), TestContext.Current.CancellationToken));
    }

    private async Task<Process> LaunchAsync() =>
        Process.GetProcessById(AppsFixture.Pid(await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11"))))));

    private static string PidOf(Process process) => process.Id.ToString(CultureInfo.InvariantCulture);
}
