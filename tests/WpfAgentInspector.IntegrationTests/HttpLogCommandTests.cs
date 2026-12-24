using System.Diagnostics;
using System.Net.Http;
using WpfAgentInspector.Agent.Diagnostics;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class HttpLogCommandTests : IDisposable
{
    private readonly WpfHost host;
    private readonly LoopbackServer server = new();
    private readonly HttpClient client = new();

    public HttpLogCommandTests(WpfHost host)
    {
        this.host = host;
        Activity.Current = null;
        HttpCapture.Install();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        HttpCapture.Uninstall();
        client.Dispose();
        server.Dispose();
    }

    [Fact]
    public async Task TraceLog_SourceHttp_ShowsMethodPathStatusAndTimeButNoQueryValueOrUser()
    {
        await GetAsync(server.Address("orders", "?token=abc123&page=2&bare", "alice"), "418 Teapot");

        var log = await host.TextAsync("trace_log", ("source", "http"));

        Assert.Matches(@"^1 http requests\n#\d+ \+\d+\.\ds GET http://127\.0\.0\.1:\d+/orders\?token=&page=&\* 418 \d+ms$", log);
        Assert.DoesNotContain("abc123", log, StringComparison.Ordinal);
        Assert.DoesNotContain("alice", log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TraceLog_SourceHttp_AddsNoTraceHeaderToTheAppsRequest()
    {
        var request = await GetAsync(server.Address("plain"), "200 OK");

        Assert.StartsWith("GET /plain HTTP/1.1", request, StringComparison.Ordinal);
        Assert.DoesNotContain("traceparent", request, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("/plain 200 ", await host.TextAsync("trace_log", ("source", "http")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TraceLog_SourceHttp_ReportsARefusedConnectionAsFailed()
    {
        var address = server.Address("down");

        server.Dispose();
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(address, Token));

        Assert.Matches(@"GET http://127\.0\.0\.1:\d+/down failed after \d+ms: HttpRequestException: \S+", await host.TextAsync("trace_log", ("source", "http")));
    }

    [Fact]
    public async Task TraceLog_SourceHttp_ShowsARunningRequestAndThenItsCancellation()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var pending = client.GetAsync(server.Address("slow"), cancellation.Token);
        using var accepted = await server.AcceptAsync(Token);
        var running = await host.TextAsync("trace_log", ("source", "http"));

        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);

        Assert.Matches(@"/slow running \d+\.\ds$", running);
        Assert.Matches(@"/slow canceled after \d+ms$", await host.TextAsync("trace_log", ("source", "http")));
    }

    [Fact]
    public async Task TraceLog_SourceHttp_FiltersCollapsesAndClears()
    {
        await GetAsync(server.Address("prices"), "200 OK");
        await GetAsync(server.Address("prices"), "200 OK");
        await GetAsync(server.Address("other"), "500 Broken");

        var unique = await host.TextAsync("trace_log", ("source", "http"), ("filter", "/PRICES 200"), ("unique", "true"));
        var newest = await host.TextAsync("trace_log", ("source", "http"), ("max", "1"));
        var cleared = await host.TextAsync("trace_log", ("source", "http"), ("clear", "true"));

        Assert.Matches(@"^1 http requests\nGET http://127\.0\.0\.1:\d+/prices 200  x2$", unique);
        Assert.Matches(@"^1/3 http requests truncated to the newest - narrow with filter= or since=\n#\d+ \S+ GET \S+/other 500 \d+ms$", newest);
        Assert.Equal("http log cleared", cleared);
        Assert.Matches(@"^0 http requests in the last \d+\.\ds$", await host.TextAsync("trace_log", ("source", "http")));
    }

    [Fact]
    public async Task TraceLog_DefaultSource_KeepsItsAnswerAndHoldsNoRequest()
    {
        Trace.WriteLine("http-default-source-probe");
        await GetAsync(server.Address("http-default-source-probe"), "200 OK");

        var log = await host.TextAsync("trace_log", ("filter", "http-default-source-probe"));

        Assert.Matches(@"^1 trace lines\n#\d+ \+\d+\.\ds http-default-source-probe$", log);
        Assert.Equal(log, await host.TextAsync("trace_log", ("filter", "http-default-source-probe"), ("source", "all")));
    }

    [Fact]
    public async Task TraceLog_AnUnknownSource_IsRefusedNamingTheTwoThatExist()
    {
        var answer = await host.TextAsync("trace_log", ("source", "smtp"));

        Assert.StartsWith("ERROR InvalidArgument: 'smtp' is not all or http for source", answer, StringComparison.Ordinal);
    }

    private async Task<string> GetAsync(Uri address, string status)
    {
        var received = server.AnswerAsync(status, Token);
        using var response = await client.GetAsync(address, Token);

        return await received;
    }
}
