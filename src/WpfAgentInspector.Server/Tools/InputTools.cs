using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class InputTools
{
    [McpServerTool(Name = "interact"), Description("Operate a control through UI Automation, the way assistive technology does - no mouse, no focus stealing, works while the app is in the background: action=click (invoke, toggle, select or expand, whichever it supports), toggle, expand, collapse, select, add-to-selection, remove-from-selection, scroll-into-view (any element), set-value value=..., set-range value=..., scroll value=up|down|pageup|pagedown|left|right, close, maximize, minimize or restore a window, or patterns to list what it supports. Waits for the UI to settle and answers the element's new state and what the action did: a covered by line names the element in front of the target's centre, so a user's click there does not reach it (popups and other windows are not checked), state: shows the element's own old -> new, opened:, closed:, hidden: and shown: name each window or popup with its eN id, text: shows a changed text old -> new, changed: counts the rest or says nothing; diff=true lists every changed element (+ added, - removed).")]
    public static Task<string> Interact(
        AgentGateway gateway,
        [Description(Text.RequiredElement)] string element,
        [Description(Text.App)] string? app = null,
        [Description("The action, default click.")] string? action = null,
        [Description("Value for set-value, set-range or scroll.")] string? value = null,
        [Description(Text.Diff)] bool diff = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "interact", new ToolArguments().Add("element", element).Add("action", InputSpelling.Action(action)).Add("value", InputSpelling.Value(action, value)).Add("diff", diff), cancellationToken);

    [McpServerTool(Name = "send_input"), Description("Type, press keys and use the mouse on element=. mode=wpf (default) works inside the app with no desktop, no focus stealing and without moving the user's mouse - text= becomes TextInput on the focused element, keys=Enter,Tab,Escape,Down raise key events, a chord such as Ctrl+S runs the matching key binding, click=right opens the ContextMenu, click=left|double|middle|hover raise the mouse events, wheel=-3 scrolls down, dragTo=<element> or dragTo=40,0 drags a splitter or thumb. mode=os sends the same as real Windows input (SendInput) after activating the window and puts the cursor back - for drag-and-drop and handlers that read the mouse position. element= is focused first for text, keys and click=left. Answers the focused element and what the input did: a covered by line (mode=wpf) names the element in front of the target's centre, so a user's click there does not reach it, opened: and closed: windows and popups with their eN ids, changed texts, and a count; diff=true lists every changed element.")]
    public static Task<string> SendInput(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("Element to focus first, or to use the mouse on.")] string? element = null,
        [Description("Text to type.")] string? text = null,
        [Description("Comma-separated keys or chords, e.g. Enter, Tab, Ctrl+S, Shift+F10.")] string? keys = null,
        [Description("left, right, double, middle or hover at the element's center.")] string? click = null,
        [Description("Mouse wheel notches over the element; negative scrolls down.")] int? wheel = null,
        [Description("Drag the element to another element (any selector) or by dx,dy.")] string? dragTo = null,
        [Description("wpf (default) or os.")] string? mode = null,
        [Description(Text.Diff)] bool diff = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "send_input", new ToolArguments().Add("element", element).Add("text", text).Add("keys", keys).Add("click", click).Add("wheel", wheel).Add("dragTo", dragTo).Add("mode", mode).Add("diff", diff), cancellationToken);
}
