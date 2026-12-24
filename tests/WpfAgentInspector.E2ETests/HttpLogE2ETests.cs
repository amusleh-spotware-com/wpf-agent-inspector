namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class HttpLogE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task TraceLog_SourceHttp_OnTheNet11Sample_ReportsNoRequests()
    {
        var log = await apps.Net11Async("trace_log", Args.Of(("source", "http")));

        Assert.Matches(@"^0 http requests in the last \d+\.\ds", log);
    }

    [Fact]
    public async Task TraceLog_SourceHttp_OnTheFrameworkSample_SaysItIsUnsupported()
    {
        var log = await apps.CallAsync("trace_log", Args.Of(("app", apps.Net48.ToString(CultureInfo.InvariantCulture)), ("source", "http")));

        Assert.StartsWith("ERROR Unsupported: the app runs on .NET Framework", log, StringComparison.Ordinal);
        Assert.Contains("remedy: call trace_log filter=http", log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TraceLog_SourceHttp_OnAnInjectedNet10App_ShowsTheRequestAnImageSends()
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        var app = apps.Net10.ToString(CultureInfo.InvariantCulture);

        listener.Start();

        var address = "http://127.0.0.1:" + ((System.Net.IPEndPoint)listener.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture) + "/pixel.png?token=secret";

        await apps.CallAsync("trace_log", Args.Of(("app", app), ("source", "http")));
        await apps.CallAsync("set_resource", Args.Of(("app", app), ("key", "AccentBrush"), ("element", "#SaveButton"), ("value", "<ImageBrush xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" ImageSource=\"" + address + "\"/>")));

        using var accepted = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        var log = await apps.CallAsync("trace_log", Args.Of(("app", app), ("source", "http"), ("filter", "pixel.png")));

        accepted.Close();
        await apps.CallAsync("set_resource", Args.Of(("app", app), ("key", "AccentBrush"), ("element", "#SaveButton"), ("value", "#FF0078D4")));

        Assert.Matches(@"^1 http requests\n#\d+ \+\d+\.\ds GET http://127\.0\.0\.1:\d+/pixel\.png\?token= running \d+\.\ds$", log);
    }
}
