using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class DiagnosticTools
{
    [McpServerTool(Name = "trace_events"), Description("Record routed events: action=start (optionally events=Click,KeyDown and element= to keep one subtree), then act, then action=read to list each event with its source element, how many elements it routed through and which element handled it. action=stop pauses, action=clear empties the buffer. The noisy mouse-move family is skipped unless named.")]
    public static Task<string> TraceEvents(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("start, read (default), stop or clear.")] string? action = null,
        [Description("Comma-separated routed event names to record; omit for all.")] string? events = null,
        [Description("Record only events from this element's subtree.")] string? element = null,
        [Description("With action=read, only events after this sequence number.")] int? since = null,
        [Description("With action=read, the newest N events, default 200.")] int? max = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "trace_events", new ToolArguments().Add("action", action).Add("events", events).Add("element", element).Add("since", since).Add("max", max), cancellationToken);

    [McpServerTool(Name = "trace_log", ReadOnly = true), Description("WPF trace output captured since the agent started - data binding, resource and markup warnings and errors - plus Trace and Debug writes of the app. source=http answers the app's HttpClient requests instead (.NET 8+): method, address without query values, status and time to the response headers, or why it failed - use it when a list is empty or a load fails, in place of a proxy. filter= narrows, unique=true collapses repeats with a count, clear=true empties the source it names.")]
    public static Task<string> TraceLog(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("Line contains this, case-insensitive.")] string? filter = null,
        [Description("Only lines after this sequence number, the highest # you have read. With source=http also a request that was running then and has ended since, marked (started as #N).")] int? since = null,
        [Description("The newest N lines, default 200.")] int? max = null,
        [Description("Collapse identical lines.")] bool unique = false,
        [Description("Empty the log.")] bool clear = false,
        [Description("all (default): the trace output; http: the app's HttpClient requests.")] string? source = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "trace_log", new ToolArguments().Add("filter", filter).Add("since", since).Add("max", max).Add("unique", unique).Add("clear", clear).Add("source", source), cancellationToken);
}
