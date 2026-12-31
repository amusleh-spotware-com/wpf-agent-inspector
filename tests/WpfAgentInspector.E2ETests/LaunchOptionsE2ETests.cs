using System.Diagnostics;
using System.Text.RegularExpressions;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed partial class LaunchOptionsE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task Launch_WithWaitFor_AnswersTheElementOnScreen_AndNamesTheVariablesWithoutTheirValues()
    {
        var answer = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")), ("env", new[] { "E2E_TOKEN=hunter2", "E2E_GONE=" }), ("waitFor", "#SaveButton")));

        try
        {
            Assert.StartsWith("launched ", answer, StringComparison.Ordinal);
            Assert.Equal("env: E2E_TOKEN set, E2E_GONE removed", answer.Split('\n')[1]);
            Assert.Matches(@"^on screen: e\d+ Button #SaveButton", answer.Split('\n')[2]);
            Assert.Contains("MainWindow #Root", answer, StringComparison.Ordinal);
            Assert.DoesNotContain("hunter2", answer, StringComparison.Ordinal);
        }
        finally
        {
            AppsFixture.KillQuietly(AppsFixture.Pid(answer));
        }
    }

    [Fact]
    public async Task Launch_WithEnv_SetsAndRemovesVariablesInTheStartedProcess()
    {
        var shell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), "cmd.exe");
        var echo = new[] { "/d", "/c", "echo", "set=%E2E_VALUE%", "gone=%WPF_AGENT_INSPECTOR_UPDATE%", "&", "exit", "3" };
        var answer = await apps.CallAsync("launch", Args.Of(("path", shell), ("args", echo), ("env", new[] { "E2E_VALUE=from-launch", "WPF_AGENT_INSPECTOR_UPDATE=" }), ("timeoutSeconds", 10)));

        Assert.StartsWith("ERROR AppExited:", answer, StringComparison.Ordinal);
        Assert.Contains("set=from-launch gone=%WPF_AGENT_INSPECTOR_UPDATE%", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Launch_WaitingForAnElementThatNeverAppears_AnswersTheLastStateAndLeavesTheAppRunning()
    {
        var answer = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")), ("waitFor", "#NoSuchElement"), ("timeoutSeconds", 15)));
        var processId = int.Parse(KeepsRunning.Match(answer).Groups[1].ValueSpan, CultureInfo.InvariantCulture);

        try
        {
            Assert.StartsWith("ERROR WaitForFailed: waitFor=#NoSuchElement was not on screen within 15 s of the start - last state: not found; ", answer, StringComparison.Ordinal);
            Assert.Contains("remedy: call find_elements app=" + processId.ToString(CultureInfo.InvariantCulture), answer, StringComparison.Ordinal);
            Assert.True(Process.TryGetProcessById(processId, out var running) && !running.HasExited);
        }
        finally
        {
            AppsFixture.KillQuietly(processId);
        }
    }

    [Fact]
    public async Task Launch_WithWaitFor_OfAnAppThatRelaunchesItself_WaitsInTheNewProcess()
    {
        var answer = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")), ("args", new[] { "--relaunch" }), ("waitFor", "#SaveButton")));

        try
        {
            Assert.Contains("relaunched itself: pid ", answer.Split('\n')[0], StringComparison.Ordinal);
            Assert.Matches(@"^on screen: e\d+ Button #SaveButton", answer.Split('\n')[1]);
        }
        finally
        {
            AppsFixture.KillQuietly(AppsFixture.Pid(answer));
        }
    }

    [Fact]
    public async Task Launch_WithAnEnvEntryThatHasNoEqualsSign_IsRefusedBeforeAnythingStarts()
    {
        var answer = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")), ("env", new[] { "hunter2" })));

        Assert.StartsWith("ERROR InvalidArgument: env entry 1 has no '='\nremedy: ", answer, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Launch_WithATimeoutOutsideItsRange_SaysTheOneItUsed()
    {
        var launched = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")), ("timeoutSeconds", 900)));
        var refused = await apps.CallAsync("launch", Args.Of(("path", string.Empty), ("timeoutSeconds", 1)));

        AppsFixture.KillQuietly(AppsFixture.Pid(launched));

        Assert.EndsWith("\ntimeoutSeconds=900 capped at 300", launched, StringComparison.Ordinal);
        Assert.StartsWith("ERROR LaunchFailed: path is empty", refused, StringComparison.Ordinal);
        Assert.EndsWith("\ntimeoutSeconds=1 raised to 5", refused, StringComparison.Ordinal);
    }

    [GeneratedRegex(@"; (\d+) WpfAgentInspector\.Sample\.Net11 keeps running")]
    private static partial Regex KeepsRunning { get; }
}
