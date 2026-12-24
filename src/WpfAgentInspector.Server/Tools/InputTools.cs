using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class InputTools
{
    [McpServerTool(Name = "interact"), Description("Operate a control through UI Automation, the way assistive technology does - no mouse, no focus stealing, works while the app is in the background: action=click (invoke, toggle, select or expand, whichever it supports), toggle, expand, collapse, select, add-to-selection, remove-from-selection, scroll-into-view, set-value value=..., set-range value=..., scroll value=up|down|pageup|pagedown|left|right, close, maximize, minimize, restore, or patterns to list what it supports. Waits for the UI to settle and answers the element's new state and what the action did: opened: and closed: name each window or popup with its eN id, text: shows a changed text old -> new, changed: counts the rest or says nothing; diff=true lists every changed element (+ added, - removed).")]
    public static Task<string> Interact(
        AgentGateway gateway,
        [Description(Text.RequiredElement)] string element,
        [Description(Text.App)] string? app = null,
        [Description("The action, default click.")] string? action = null,
        [Description("Value for set-value, set-range or scroll.")] string? value = null,
        [Description(Text.Diff)] bool diff = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "interact", new ToolArguments().Add("element", element).Add("action", action).Add("value", value).Add("diff", diff), cancellationToken);

    [McpServerTool(Name = "send_input"), Description("Type and press keys. mode=wpf (default) synthesizes input inside the app - text= becomes TextInput on the focused element, keys=Enter,Tab,Escape,Down raise key events, and a chord such as Ctrl+S runs the matching key binding - with no desktop and no focus stealing. mode=os sends real Windows input (SendInput) after activating the window, and also click=left|right|double on element. element= focuses that element first. Answers the focused element and what the input did: opened: and closed: windows and popups with their eN ids, changed texts, and a count; diff=true lists every changed element.")]
    public static Task<string> SendInput(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("Element to focus first.")] string? element = null,
        [Description("Text to type.")] string? text = null,
        [Description("Comma-separated keys or chords, e.g. Enter, Tab, Ctrl+S, Shift+F10.")] string? keys = null,
        [Description("mode=os only: left, right or double click at the element's center.")] string? click = null,
        [Description("wpf (default) or os.")] string? mode = null,
        [Description(Text.Diff)] bool diff = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "send_input", new ToolArguments().Add("element", element).Add("text", text).Add("keys", keys).Add("click", click).Add("mode", mode).Add("diff", diff), cancellationToken);
}
