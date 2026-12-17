using System.Diagnostics;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class DiagnosticCommandTests(WpfHost host)
{
    [Fact]
    public async Task GetLayout_ReportsSizesMarginsAndPlacement()
    {
        var layout = await host.TextAsync("get_layout", ("element", "#ButtonRow"));

        Assert.Contains("actual: ", layout, StringComparison.Ordinal);
        Assert.Contains("margin=0,0,0,8", layout, StringComparison.Ordinal);
        Assert.Contains("in window: ", layout, StringComparison.Ordinal);
        Assert.Contains("on screen: ", layout, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetXaml_SerializesTheLiveElement()
    {
        var xaml = await host.TextAsync("get_xaml", ("element", "#AgreeBox"));
        var template = await host.TextAsync("get_xaml", ("element", "#AgreeBox"), ("template", "true"));

        Assert.Contains("<CheckBox", xaml, StringComparison.Ordinal);
        Assert.Contains("Name=\"AgreeBox\"", xaml, StringComparison.Ordinal);
        Assert.Contains("<ControlTemplate", template, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Highlight_AdornsTheElement()
    {
        var highlighted = await host.TextAsync("highlight", ("element", "#SaveButton"), ("seconds", "1"));

        Assert.StartsWith("highlighting e", highlighted, StringComparison.Ordinal);
        Assert.Contains("for 1 s", highlighted, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TraceLog_CapturesTraceWritesAndCollapsesRepeats()
    {
        Trace.WriteLine("wpf-agent-inspector-probe-line");
        Trace.WriteLine("wpf-agent-inspector-probe-line");

        var log = await host.TextAsync("trace_log", ("filter", "wpf-agent-inspector-probe"), ("unique", "true"));

        Assert.StartsWith("1 trace lines", log, StringComparison.Ordinal);
        Assert.Contains("wpf-agent-inspector-probe-line  x2", log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Hello_ReportsTheProtocolAndRuntime()
    {
        var hello = await host.TextAsync("hello");

        Assert.Contains("protocol=1", hello, StringComparison.Ordinal);
        Assert.Contains("runtime=.NET", hello, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnknownCommand_IsRefusedListingTheKnownOnes()
    {
        var reply = await host.SendAsync("teleport");

        Assert.False(reply.Succeeded);
        Assert.StartsWith("ERROR UnknownCommand", reply.Text, StringComparison.Ordinal);
        Assert.Contains("get_tree", reply.Text, StringComparison.Ordinal);
    }
}
