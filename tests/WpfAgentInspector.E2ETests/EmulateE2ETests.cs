namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class EmulateE2ETests(AppsFixture apps)
{
    private const string SaveAsOutside = @"#SaveAsButton .* past the window edge";

    [Fact]
    public async Task WidthAndScale_MakeAuditUiFindTheOverflow_AndResetRemovesIt()
    {
        var before = await apps.Net11Async("audit_ui", Args.Of(("max", 200)));
        var emulated = await apps.Net11Async("emulate", Args.Of(("width", 450), ("scale", 1.5)));
        var audit = await apps.Net11Async("audit_ui", Args.Of(("max", 200)));
        await apps.Net11Async("emulate", Args.Of(("reset", true)));
        var after = await apps.Net11Async("audit_ui", Args.Of(("max", 200)));

        Assert.DoesNotMatch(SaveAsOutside, before);
        Assert.Matches(@"^e\d+ MainWindow #Root .* 450x\d+.*: size \(was \d+x\d+\), layout scale 1\.5 \(not a monitor DPI change\)\nnext: audit_ui$", emulated);
        Assert.Matches(SaveAsOutside, audit);
        Assert.DoesNotMatch(SaveAsOutside, after);
        Assert.Equal("nothing is emulated", await apps.Net11Async("emulate", Args.Of()));
    }

    [Fact]
    public async Task Culture_IsKeptByTheNetFrameworkUiThread_AndResetRestoresIt()
    {
        var app = apps.Net48.ToString(CultureInfo.InvariantCulture);
        var before = await apps.CallAsync("app_info", Args.Of(("app", app)));
        await apps.CallAsync("emulate", Args.Of(("app", app), ("culture", "de-DE")));
        var shown = await apps.CallAsync("app_info", Args.Of(("app", app)));
        await apps.CallAsync("emulate", Args.Of(("app", app), ("reset", true)));
        var after = await apps.CallAsync("app_info", Args.Of(("app", app)));

        Assert.Contains("culture=de-DE ui-culture=de-DE", shown, StringComparison.Ordinal);
        Assert.Equal(before.Split('\n')[1], after.Split('\n')[1]);
    }
}
