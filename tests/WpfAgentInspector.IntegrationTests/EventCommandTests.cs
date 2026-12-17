namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class EventCommandTests(WpfHost host)
{
    [Fact]
    public async Task TraceEvents_RecordsAClickWithItsSourceAndRoute()
    {
        var started = await host.TextAsync("trace_events", ("action", "start"), ("events", "Click"));

        await host.TextAsync("interact", ("element", "#SaveButton"));

        var events = await host.TextAsync("trace_events", ("action", "read"));
        var stopped = await host.TextAsync("trace_events", ("action", "stop"));

        Assert.StartsWith("tracing Click anywhere in the app", started, StringComparison.Ordinal);
        Assert.Matches(@"#\d+ \+\d+\.\d+s ButtonBase\.Click  src=e\d+ Button #SaveButton  route=\d+", events);
        Assert.StartsWith("tracing stopped", stopped, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TraceEvents_ScopedToAnElement_IgnoresEventsElsewhere()
    {
        await host.TextAsync("trace_events", ("action", "start"), ("events", "Click"), ("element", "#DetailsExpander"));
        await host.TextAsync("interact", ("element", "#SaveButton"));

        var events = await host.TextAsync("trace_events", ("action", "read"));

        await host.TextAsync("trace_events", ("action", "stop"));

        Assert.StartsWith("0 events", events, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TraceEvents_UnknownAction_IsRefused()
    {
        var reply = await host.SendAsync("trace_events", ("action", "rewind"));

        Assert.False(reply.Succeeded);
        Assert.Contains("start, stop, read or clear", reply.Text, StringComparison.Ordinal);
    }
}
