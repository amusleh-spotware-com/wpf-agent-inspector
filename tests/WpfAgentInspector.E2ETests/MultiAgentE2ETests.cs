namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class MultiAgentE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task TwoServers_InspectTheSameAppConcurrently()
    {
        await using var second = await ServerProcess.StartAsync(ServerProcess.IsolatedEnvironment(), TestContext.Current.CancellationToken);
        var app = apps.Net11.ToString(CultureInfo.InvariantCulture);
        var attached = await second.CallAsync("attach", Args.Of(("app", app)), TestContext.Current.CancellationToken);
        var calls = Enumerable.Range(0, 6).Select(index => (index % 2 is 0 ? second : apps.Server).CallAsync("get_tree", Args.Of(("app", app), ("element", "#ButtonRow")), TestContext.Current.CancellationToken));
        var trees = await Task.WhenAll(calls);

        Assert.Contains("(agent already running)", attached, StringComparison.Ordinal);
        Assert.All(trees, tree => Assert.Contains("Button #SaveButton", tree, StringComparison.Ordinal));
        Assert.Single(trees.Distinct(StringComparer.Ordinal));
    }

    [Fact]
    public async Task OneServer_QueriesThreeAppsInParallel()
    {
        var calls = new[] { apps.Net11, apps.Net10, apps.Net48 }.Select(processId => apps.CallAsync("app_info", Args.Of(("app", processId.ToString(CultureInfo.InvariantCulture)))));
        var answers = await Task.WhenAll(calls);

        Assert.Contains("runtime=.NET 11.", answers[0], StringComparison.Ordinal);
        Assert.Contains("runtime=.NET 10.", answers[1], StringComparison.Ordinal);
        Assert.Contains("runtime=.NET Framework", answers[2], StringComparison.Ordinal);
    }
}
