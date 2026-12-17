namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class CheckCommandTests(WpfHost host)
{
    [Fact]
    public async Task Assert_PassesOnTheTrueValue_AndFailsWithTheActualValueAndAPng()
    {
        var passed = await host.TextAsync("assert", ("element", "#NameBox"), ("property", "Width"), ("equals", "200"));
        var failed = await host.SendAsync("assert", ("element", "#NameBox"), ("property", "Width"), ("equals", "250"));
        var gone = await host.TextAsync("assert", ("element", "#NoSuchElement"), ("gone", "true"));

        Assert.Matches(@"^PASS e\d+ TextBox #NameBox( @\S+)? \.Width = 200$", passed);
        Assert.StartsWith("FAIL expected #NameBox.Width == 250\nactual: ", failed.Text, StringComparison.Ordinal);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], failed.Binary![..4]);
        Assert.Equal("PASS #NoSuchElement is gone", gone);
    }

    [Fact]
    public async Task Snapshot_DiffAfterAChange_ListsIt_AndAnUnknownNameIsRefused()
    {
        await host.TextAsync("snapshot", ("name", "integration"), ("element", "#Panel"));
        await host.TextAsync("set_property", ("element", "#StatusText"), ("name", "Text"), ("value", "snapshot changed"));

        try
        {
            var diff = await host.TextAsync("snapshot", ("name", "integration"), ("action", "diff"));
            var unknown = await host.TextAsync("snapshot", ("name", "never-taken"), ("action", "diff"));

            Assert.Contains("+ ", diff, StringComparison.Ordinal);
            Assert.Contains("\"snapshot changed\"", diff, StringComparison.Ordinal);
            Assert.StartsWith("ERROR OperationFailed: no snapshot named 'never-taken'", unknown, StringComparison.Ordinal);
        }
        finally
        {
            await host.TextAsync("set_property", ("element", "#StatusText"), ("name", "Text"), ("revert", "true"));
        }
    }

    [Fact]
    public async Task SetProperty_Revert_RestoresTheValueSetBeforeTheFirstEdit()
    {
        await host.TextAsync("set_property", ("element", "#NameBox"), ("name", "Width"), ("value", "333"));
        await host.TextAsync("set_property", ("element", "#NameBox"), ("name", "Width"), ("value", "444"));
        var reverted = await host.TextAsync("set_property", ("element", "#NameBox"), ("name", "Width"), ("revert", "true"));

        Assert.Matches(@"^reverted e\d+ TextBox #NameBox( @\S+)? Width = 200 +Local", reverted);
        Assert.Equal(200, await host.RunAsync(() => ((System.Windows.FrameworkElement)System.Windows.LogicalTreeHelper.FindLogicalNode(host.Window, "NameBox")).Width));
    }
}
