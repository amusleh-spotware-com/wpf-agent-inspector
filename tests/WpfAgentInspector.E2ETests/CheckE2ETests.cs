using ModelContextProtocol.Protocol;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class CheckE2ETests(AppsFixture apps)
{
    private const string NameBox = "#NameBox";

    private string App => apps.Net11.ToString(CultureInfo.InvariantCulture);

    [Fact]
    public async Task Assert_PassesOnTheTrueValue_AndFailsWithExpectedActualAndAScreenshot()
    {
        var passed = await apps.CallAsync("assert", Args.Of(("app", App), ("element", NameBox), ("property", "Width"), ("equals", "200")));
        var failed = await apps.Server.CallRawAsync("assert", Args.Of(("app", App), ("element", NameBox), ("property", "Width"), ("equals", "300")), TestContext.Current.CancellationToken);
        var text = Assert.Single(failed.Content.OfType<TextContentBlock>()).Text;

        Assert.Matches(@"^PASS e\d+ TextBox #NameBox @NameInput \.Width = 200$", passed);
        Assert.StartsWith("FAIL expected #NameBox.Width == 300\nactual: ", text, StringComparison.Ordinal);
        Assert.Contains(".Width = 200", text, StringComparison.Ordinal);
        Assert.Equal("image/png", Assert.Single(failed.Content.OfType<ImageContentBlock>()).MimeType);
    }

    [Fact]
    public async Task Snapshot_TakeChangeDiff_ListsTheChangedNode_AndRevertLeavesNothing()
    {
        await apps.CallAsync("snapshot", Args.Of(("app", App), ("name", "e2e"), ("element", "#ButtonRow")));
        await apps.CallAsync("set_property", Args.Of(("app", App), ("element", "#DisabledButton"), ("name", "Content"), ("value", "Renamed")));
        var changed = await apps.CallAsync("snapshot", Args.Of(("app", App), ("name", "e2e"), ("action", "diff")));
        var reverted = await apps.CallAsync("set_property", Args.Of(("app", App), ("element", "#DisabledButton"), ("name", "Content"), ("revert", true)));
        var unchanged = await apps.CallAsync("snapshot", Args.Of(("app", App), ("name", "e2e"), ("action", "diff")));

        Assert.StartsWith("against snapshot 'e2e':\nchanged: +", changed, StringComparison.Ordinal);
        Assert.Contains("\"Renamed\"", changed, StringComparison.Ordinal);
        Assert.Contains("Content = \"Disabled\"", reverted, StringComparison.Ordinal);
        Assert.Equal("against snapshot 'e2e':\nchanged: nothing in the window's tree", unchanged);
    }

    [Fact]
    public async Task SetProperty_Revert_RestoresTheOriginalLocalValue_AndASecondRevertIsRefused()
    {
        await apps.CallAsync("set_property", Args.Of(("app", App), ("element", NameBox), ("name", "Width"), ("value", "321")));
        var reverted = await apps.CallAsync("set_property", Args.Of(("app", App), ("element", NameBox), ("name", "Width"), ("revert", true)));
        var again = await apps.CallAsync("set_property", Args.Of(("app", App), ("element", NameBox), ("name", "Width"), ("revert", true)));

        Assert.Matches(@"^reverted e\d+ TextBox #NameBox @NameInput Width = 200 +Local", reverted);
        Assert.StartsWith("ERROR OperationFailed: nothing to revert: .Width of ", again, StringComparison.Ordinal);
    }
}
