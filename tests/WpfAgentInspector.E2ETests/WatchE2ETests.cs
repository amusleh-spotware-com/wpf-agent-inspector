namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class WatchE2ETests(AppsFixture apps)
{
    private const string Box = "#AgreeBox";

    [Fact]
    public Task WatchProperty_CatchesAStateThatCameAndWentBetweenTwoCalls_OnNet11() => CatchesTheTransientStateAsync(apps.Net11, "set_Agreed");

    [Fact]
    public Task WatchProperty_CatchesAStateThatCameAndWentBetweenTwoCalls_OnNet48() => CatchesTheTransientStateAsync(apps.Net48, "(set_Agreed|Set|Raise)");

    private async Task CatchesTheTransientStateAsync(int processId, string setter)
    {
        var app = processId.ToString(CultureInfo.InvariantCulture);

        await AgreeAsync(app, "False");

        var started = await apps.CallAsync("watch_property", Args.Of(("app", app), ("action", "start"), ("element", Box), ("name", "IsChecked")));

        await apps.CallAsync("watch_property", Args.Of(("app", app), ("action", "start"), ("element", Box), ("name", "Agreed")));
        await AgreeAsync(app, "True");
        await AgreeAsync(app, "False");

        var visual = await apps.CallAsync("watch_property", Args.Of(("app", app), ("element", Box), ("name", "IsChecked")));
        var model = await apps.CallAsync("watch_property", Args.Of(("app", app), ("element", Box), ("name", "Agreed")));
        var stopped = await apps.CallAsync("watch_property", Args.Of(("app", app), ("action", "stop")));

        Assert.Matches(@"^watching e\d+ CheckBox #AgreeBox \.IsChecked = False - act", started);
        Assert.StartsWith("2 changes", visual, StringComparison.Ordinal);
        Assert.Matches(@"\.IsChecked False -> True source=Local \+Expression by MainViewModel\." + setter + @"\b", visual);
        Assert.Contains(".IsChecked True -> False source=Local +Expression", visual, StringComparison.Ordinal);
        Assert.StartsWith("2 changes", model, StringComparison.Ordinal);
        Assert.Matches(@"\.Agreed False -> True source=CLR by MainViewModel\." + setter + @"\b", model);
        Assert.StartsWith("stopped 2 watches", stopped, StringComparison.Ordinal);
    }

    private Task<string> AgreeAsync(string app, string value) =>
        apps.CallAsync("set_property", Args.Of(("app", app), ("element", Box), ("name", "DataContext.Agreed"), ("value", value)));
}
