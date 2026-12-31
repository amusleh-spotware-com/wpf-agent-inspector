using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed partial class HttpLogCursorE2ETests(AppsFixture apps)
{
    [GeneratedRegex(@"\n#(\d+) \S+ GET \S+/late\.png (?:running \S+|404 \d+ms \(started as #(\d+)\))$")]
    private static partial Regex Line { get; }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string App => apps.Net10.ToString(CultureInfo.InvariantCulture);

    [Fact]
    public async Task TraceLog_SourceHttpSince_OnAnInjectedNet10App_ListsTheEndOfARunningRequestOnce()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);

        listener.Start();
        await ReadAsync(0);
        await PaintAsync("<ImageBrush xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" ImageSource=\"http://" + listener.LocalEndpoint + "/late.png\"/>");

        using var accepted = await listener.AcceptTcpClientAsync(Token);
        var running = Line.Match(await ReadAsync(0)).Groups[1].Value;

        await AnswerAsync(accepted);

        var ended = Line.Match(await EndedAsync(int.Parse(running, CultureInfo.InvariantCulture)));

        await PaintAsync("#FF0078D4");

        Assert.Equal(running, ended.Groups[2].Value);
        Assert.Equal("0 http requests", await ReadAsync(int.Parse(ended.Groups[1].Value, CultureInfo.InvariantCulture)));
    }

    private static async Task AnswerAsync(TcpClient accepted)
    {
        var stream = accepted.GetStream();

        Assert.NotEqual(0, await stream.ReadAsync(new byte[4096], Token));
        await stream.WriteAsync("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\n\r\n"u8.ToArray(), Token);
    }

    private async Task<string> EndedAsync(int since)
    {
        var started = Stopwatch.GetTimestamp();
        var log = await ReadAsync(since);

        while (log.StartsWith("0 ", StringComparison.Ordinal) && Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10))
        {
            await Task.Delay(50, Token);
            log = await ReadAsync(since);
        }

        return log;
    }

    private Task<string> ReadAsync(int since) =>
        apps.CallAsync("trace_log", Args.Of(("app", App), ("source", "http"), ("filter", "late.png"), ("since", since)));

    private Task<string> PaintAsync(string brush) =>
        apps.CallAsync("set_resource", Args.Of(("app", App), ("key", "AccentBrush"), ("element", "#SaveButton"), ("value", brush)));
}
