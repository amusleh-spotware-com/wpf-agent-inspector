namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class ReplayTextsE2ETests(AppsFixture apps)
{
    private const string Flow = """
        {
          "version": 1,
          "app": "WpfAgentInspector.Sample.Net11",
          "steps": [
            { "tool": "interact", "arguments": { "element": "@NameInput", "action": "set-value", "value": "started" } },
            { "tool": "interact", "arguments": { "element": "@NameInput", "action": "set-value", "value": "<not recorded>" }, "blocker": "the password text was not recorded" },
            { "tool": "assert", "arguments": { "element": "@NameInput", "property": "Text", "equals": "hunter2" } }
          ]
        }
        """;

    [Fact]
    public async Task Replay_AStepWhoseTextWasLeftOut_RunsNothingWithoutTexts_AndNeverRepeatsThem()
    {
        var json = Path.Combine(Directory.CreateTempSubdirectory("wai-e2e-texts-").FullName, "flow.json");
        var processId = AppsFixture.Pid(await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")))));

        await File.WriteAllTextAsync(json, Flow, TestContext.Current.CancellationToken);

        try
        {
            await ReplayAsync(processId.ToString(CultureInfo.InvariantCulture), json);
        }
        finally
        {
            AppsFixture.KillQuietly(processId);
        }

        Assert.Equal(Flow, await File.ReadAllTextAsync(json, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Record_TextsWithoutReplay_AreRefused() =>
        Assert.Equal(
            "ERROR InvalidArgument: texts= belongs to action=replay\nremedy: drop texts=, or pass action=replay",
            await apps.Net11Async("record", Args.Of(("action", "export"), ("texts", new[] { "2=hunter2" }))));

    private async Task ReplayAsync(string app, string json)
    {
        var refused = await ReplayWithAsync(app, json, []);
        var untouched = await apps.CallAsync("assert", Args.Of(("app", app), ("element", "@NameInput"), ("property", "Text"), ("equals", "started")));
        var passed = await ReplayWithAsync(app, json, ["2=hunter2"]);
        var failed = await ReplayWithAsync(app, json, ["2=swordfish"]);

        Assert.StartsWith("ERROR TextNeeded: texts= must give what these steps did not record, so no step ran:\n2 interact element=@NameInput action=set-value value=\"<not recorded>\"\nremedy: pass texts=[\"2=<value>\"]", refused, StringComparison.Ordinal);
        Assert.StartsWith("FAIL ", untouched, StringComparison.Ordinal);
        Assert.Equal("PASS 3 steps", passed);
        Assert.StartsWith("FAIL step 3 of 3: assert element=@NameInput property=Text equals=hunter2 - FAIL expected @NameInput.Text == hunter2\nactual: ", failed, StringComparison.Ordinal);
        Assert.DoesNotContain("swordfish", failed, StringComparison.Ordinal);
    }

    private Task<string> ReplayWithAsync(string app, string json, string[] texts) =>
        apps.CallAsync("record", Args.Of(("app", app), ("action", "replay"), ("path", json), ("texts", texts)));
}
