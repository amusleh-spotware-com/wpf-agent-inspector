using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class StateTools
{
    [McpServerTool(Name = "force_state"), Description("Hold an element in hover, pressed, focused or disabled, or in a VisualState of its template, without moving the mouse or taking focus, so its trigger styles can be read, audited and captured. Answers which triggers became ACTIVE. The state stays until clear=true, which restores what was there, or until real input changes it. Without state= it lists the states the element's triggers test and its visual states, the current ones marked. Use instead of moving the mouse over a control before a screenshot.")]
    public static Task<string> ForceState(
        AgentGateway gateway,
        [Description(Text.RequiredElement)] string element,
        [Description(Text.App)] string? app = null,
        [Description("hover, pressed, focused, disabled, or the name of a VisualState; omit to list them. focused runs the app's GotFocus handlers.")] string? state = null,
        [Description("Restore everything force_state changed on this element.")] bool clear = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "force_state", new ToolArguments().Add("element", element).Add("state", state).Add("clear", clear), cancellationToken);
}
