using System.Text.RegularExpressions;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed partial class RecordE2ETests(AppsFixture apps)
{
    private const string Steps =
        "\n1 interact element=@NameInput action=set-value value=\"Recorded name\"" +
        "\n2 assert element=@NameInput property=Text equals=\"Recorded name\"" +
        "\n3 send_input element=@NameInput keys=Tab";

    [Fact]
    public async Task Record_InteractAndAssert_ReplaysInAFreshApp_AndFailsOnAChangedExpectation()
    {
        var folder = Directory.CreateTempSubdirectory("wai-e2e-record-").FullName;
        var json = Path.Combine(folder, "flow.json");
        var test = Path.Combine(folder, "FlowTest.cs");

        await InAFreshAppAsync(app => RecordAsync(app, json, test));
        await InAFreshAppAsync(app => ReplayAsync(app, json));

        Assert.Contains("\n        Find(cf => cf.ByAutomationId(\"NameInput\")).Focus(); Keyboard.Type(VirtualKeyShort.TAB); Wait.UntilInputIsProcessed();\n", await File.ReadAllTextAsync(test, TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Record_AnUnknownAction_AndAReplayOfAMissingFile_AreRefusedWithARemedy()
    {
        var action = await apps.Net11Async("record", Args.Of(("action", "rewind")));
        var missing = await apps.Net11Async("record", Args.Of(("action", "replay"), ("path", Path.Combine(Path.GetTempPath(), "wai-no-such-flow.json"))));

        Assert.Equal("ERROR InvalidArgument: 'rewind' is not a valid action\nremedy: pass action=start, stop, read, replay or export", action);
        Assert.StartsWith("ERROR FileNotFound: no recording at ", missing, StringComparison.Ordinal);
    }

    private async Task RecordAsync(string app, string json, string test)
    {
        var started = await DriveAsync(app);
        var read = await apps.CallAsync("record", Args.Of(("app", app)));
        var exported = await apps.CallAsync("record", Args.Of(("app", app), ("action", "export"), ("path", json)));

        await apps.CallAsync("record", Args.Of(("app", app), ("action", "export"), ("format", "xunit"), ("path", test)));

        Assert.Equal("recording " + app + " WpfAgentInspector.Sample.Net11 - 0 steps", started);
        Assert.Equal("stopped " + app + " WpfAgentInspector.Sample.Net11 - 3 steps" + Steps, read);
        Assert.EndsWith("\nsaved " + json, exported, StringComparison.Ordinal);
    }

    private async Task<string> DriveAsync(string app)
    {
        var id = PassedElement.Match(await apps.CallAsync("assert", Args.Of(("app", app), ("element", "#NameBox")))).Groups[1].Value;
        var started = await apps.CallAsync("record", Args.Of(("app", app), ("action", "start")));

        await apps.CallAsync("interact", Args.Of(("app", app), ("element", id), ("action", "set-value"), ("value", "Recorded name")));
        await apps.CallAsync("assert", Args.Of(("app", app), ("element", "#NameBox"), ("property", "Text"), ("equals", "Recorded name")));
        await apps.CallAsync("assert", Args.Of(("app", app), ("element", "#NameBox"), ("property", "Text"), ("equals", "a failed check is not a step")));
        await apps.CallAsync("send_input", Args.Of(("app", app), ("element", "#NameBox"), ("keys", "Tab")));
        await apps.CallAsync("record", Args.Of(("app", app), ("action", "stop")));
        await apps.CallAsync("interact", Args.Of(("app", app), ("element", "#AgreeBox")));

        return started;
    }

    private async Task ReplayAsync(string app, string json)
    {
        var passed = await apps.CallAsync("record", Args.Of(("app", app), ("action", "replay"), ("path", json)));
        var text = await File.ReadAllTextAsync(json, TestContext.Current.CancellationToken);

        await File.WriteAllTextAsync(json, text.Replace("\"equals\": \"Recorded name\"", "\"equals\": \"Another name\"", StringComparison.Ordinal), TestContext.Current.CancellationToken);

        var failed = await apps.CallAsync("record", Args.Of(("app", app), ("action", "replay"), ("path", json)));

        Assert.Equal("PASS 3 steps", passed);
        Assert.StartsWith("FAIL step 2 of 3: assert element=@NameInput property=Text equals=\"Another name\" - FAIL expected @NameInput.Text == Another name\nactual: ", failed, StringComparison.Ordinal);
    }

    private async Task InAFreshAppAsync(Func<string, Task> work)
    {
        var processId = AppsFixture.Pid(await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")))));

        try
        {
            await work(processId.ToString(CultureInfo.InvariantCulture));
        }
        finally
        {
            AppsFixture.KillQuietly(processId);
        }
    }

    [GeneratedRegex(@"^PASS (e\d+) ")]
    private static partial Regex PassedElement { get; }
}
