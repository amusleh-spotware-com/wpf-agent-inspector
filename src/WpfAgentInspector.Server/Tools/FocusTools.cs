using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class FocusTools
{
    [McpServerTool(Name = "set_focus"), Description("Give an element keyboard focus and answer what holds focus afterwards; activate=true brings its window to the front first, bringIntoView=true scrolls it into view.")]
    public static Task<string> SetFocus(
        AgentGateway gateway,
        [Description(Text.RequiredElement)] string element,
        [Description(Text.App)] string? app = null,
        [Description("Activate the window first.")] bool activate = false,
        [Description("Scroll the element into view.")] bool bringIntoView = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "set_focus", new ToolArguments().Add("element", element).Add("activate", activate).Add("bringIntoView", bringIntoView), cancellationToken);

    [McpServerTool(Name = "wait_for", ReadOnly = true), Description("Wait until an element exists, until property= equals equals=, or until it is gone=true, polling the live tree every 100 ms up to timeoutMs (default 5000, max 300000). Answers the satisfying state and how long it took, or the last state on timeout. Use instead of sleeping between actions.")]
    public static Task<string> WaitFor(
        AgentGateway gateway,
        [Description(Text.RequiredElement)] string element,
        [Description(Text.App)] string? app = null,
        [Description("Property path that must match.")] string? property = null,
        [Description("Value the property must equal; omit to require non-null.")] string? equals = null,
        [Description("Wait for the element to disappear.")] bool gone = false,
        [Description("Timeout in milliseconds, default 5000.")] int? timeoutMs = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "wait_for", new ToolArguments().Add("element", element).Add("property", property).Add("equals", equals).Add("gone", gone).Add("timeoutMs", timeoutMs), cancellationToken);
}
