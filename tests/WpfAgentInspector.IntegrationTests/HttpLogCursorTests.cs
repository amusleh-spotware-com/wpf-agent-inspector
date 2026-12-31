using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using WpfAgentInspector.Agent.Diagnostics;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class HttpLogCursorTests : IDisposable
{
    private readonly WpfHost host;
    private readonly LoopbackServer server = new();
    private readonly HttpClient client = new();

    public HttpLogCursorTests(WpfHost host)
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
    public async Task TraceLog_SinceARunningRequest_ListsItsEndOnceForEveryCursor()
    {
        var running = await SlowThenFastAsync();

        Assert.Matches($@"^2 http requests\n#{running + 2} \S+ GET \S+/fast 200 \d+ms\n#{running + 3} \S+ GET \S+/slow canceled after \d+ms \(started as #{running}\)$", await ReadAsync(running));
        Assert.Matches($@"^1 http requests\n#{running + 3} \S+ GET \S+/slow canceled after \d+ms \(started as #{running}\)$", await ReadAsync(running + 2));
        Assert.Equal("0 http requests", await ReadAsync(running + 3));
    }

    [Fact]
    public async Task TraceLog_WithoutSince_KeepsTheOrderOfTheStartsAndMarksNothing()
    {
        var running = await SlowThenFastAsync();

        Assert.Matches($@"^2 http requests\n#{running + 3} \S+ GET \S+/slow canceled after \d+ms\n#{running + 2} \S+ GET \S+/fast 200 \d+ms$", await host.TextAsync("trace_log", ("source", "http")));
    }

    [Fact]
    public async Task TraceLog_SinceARequestThatWasClearedWhileRunning_DoesNotListItsEnd()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var pending = client.GetAsync(server.Address("slow"), cancellation.Token);
        using var accepted = await server.AcceptAsync(Token);
        var running = Newest(await ReadAsync(0));

        await host.TextAsync("trace_log", ("source", "http"), ("clear", "true"));
        await CancelAsync(cancellation, pending);

        Assert.Matches(@"^0 http requests in the last \d+\.\ds$", await ReadAsync(running));
    }

    private static int Newest(string log)
    {
        var number = log.AsSpan(log.LastIndexOf('#') + 1);

        return int.Parse(number[..number.IndexOf(' ')], CultureInfo.InvariantCulture);
    }

    private static async Task CancelAsync(CancellationTokenSource cancellation, Task pending)
    {
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    private async Task<int> SlowThenFastAsync()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var pending = client.GetAsync(server.Address("slow"), cancellation.Token);
        using var accepted = await server.AcceptAsync(Token);
        var running = Newest(await ReadAsync(0));
        var answered = server.AnswerAsync("200 OK", Token);
        using var response = await client.GetAsync(server.Address("fast"), Token);

        await answered;
        await CancelAsync(cancellation, pending);

        return running;
    }

    private Task<string> ReadAsync(int since) =>
        host.TextAsync("trace_log", ("source", "http"), ("since", since.ToString(CultureInfo.InvariantCulture)));
}
