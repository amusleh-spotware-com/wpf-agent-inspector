using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class HealthTools
{
    [McpServerTool(Name = "ui_health", ReadOnly = true), Description("Measure whether the app is smooth while you drive it from another call: per UI thread the input latency (p50 and max), frames per second, the longest frame gap and the number of visual elements, plus working set, managed heap, garbage collections, handles, GDI and USER objects and threads. The last line is a verdict that names what is over its limit, or ok. Answers with the blocked time when the UI thread hangs. Replaces judging a slow or frozen screen by eye.")]
    public static Task<string> UiHealth(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("How long to sample, 1 to 10 seconds, default 2.")] int? seconds = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "ui_health", new ToolArguments().Add("seconds", seconds), cancellationToken);
}
