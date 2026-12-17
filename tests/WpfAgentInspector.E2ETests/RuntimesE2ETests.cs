namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class RuntimesE2ETests(AppsFixture apps)
{
    public static TheoryData<string> Runtimes => ["Net10", "Net48"];

    [Theory]
    [MemberData(nameof(Runtimes))]
    public async Task InjectedAgent_InspectsAndDrivesTheApp(string runtime)
    {
        var app = (runtime is "Net10" ? apps.Net10 : apps.Net48).ToString(CultureInfo.InvariantCulture);
        var tree = await apps.CallAsync("get_tree", Args.Of(("app", app), ("element", "#ButtonRow")));
        var name = await apps.CallAsync("get_property", Args.Of(("app", app), ("name", "DataContext.CustomerName")));
        var clicked = await apps.CallAsync("interact", Args.Of(("app", app), ("element", "#SaveButton")));
        var status = await apps.CallAsync("wait_for", Args.Of(("app", app), ("element", "#StatusText"), ("property", "Text"), ("equals", "Saved Alice")));
        var errors = await apps.CallAsync("binding_errors", Args.Of(("app", app)));

        Assert.Contains("Button #SaveButton \"Save\"", tree, StringComparison.Ordinal);
        Assert.Contains("value: \"Alice\"", name, StringComparison.Ordinal);
        Assert.StartsWith("invoke e", clicked, StringComparison.Ordinal);
        Assert.StartsWith("satisfied after ", status, StringComparison.Ordinal);
        Assert.Contains("#BrokenBinding .Text", errors, StringComparison.Ordinal);
    }
}
