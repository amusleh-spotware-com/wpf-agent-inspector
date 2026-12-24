using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class TreeTools
{
    [McpServerTool(Name = "app_info", ReadOnly = true), Description("Summary of an attached app: pid, runtime, WPF version, agent mode, the Application object (type, shutdown mode, main window, resource count, culture) and every root - windows and open popups - with its UI thread, state and size.")]
    public static Task<string> AppInfo(AgentGateway gateway, [Description(Text.App)] string? app = null, CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "app_info", new ToolArguments(), cancellationToken);

    [McpServerTool(Name = "get_tree", ReadOnly = true), Description("The live element tree, one indented line per node: eN id, type, #Name, @AutomationId, text, actual size and flags (hidden, collapsed, disabled, focused). tree=visual (default) hides control-template and text-editor internals unless parts=true; tree=logical follows the logical tree; tree=automation shows UI Automation peers with their control type and supported patterns. Covers every window, popup and UI thread. Use instead of a screenshot to see what is on screen.")]
    public static Task<string> GetTree(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("Root element of the subtree; omit for every visible window and popup.")] string? element = null,
        [Description("visual (default), logical or automation.")] string? tree = null,
        [Description("Maximum depth below the root, default 12.")] int? depth = null,
        [Description("Maximum nodes, default 400.")] int? max = null,
        [Description("Show control-template parts (borders, presenters) and text-editor internals too.")] bool parts = false,
        [Description("Include invisible roots such as closed popups.")] bool hidden = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "get_tree", new ToolArguments().Add("element", element).Add("tree", tree).Add("depth", depth).Add("max", max).Add("parts", parts).Add("hidden", hidden), cancellationToken);

    [McpServerTool(Name = "find_elements", ReadOnly = true), Description("Search the live tree: query (a word or phrase matched against name, automation id, displayed text and type, or a selector - start here), type (base types match unless exact=true), name (x:Name, * wildcards), automationId, text (contains, case-insensitive), or a property=value predicate such as property=IsEnabled value=False. Answers each match with its eN id and parent; no match answers what was searched and the closest elements. Use instead of walking get_tree by hand.")]
    public static Task<string> FindElements(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("Contained, case-insensitive, in the element's name, automation id, displayed text or type name; several words that match nothing together are tried one by one. Also a selector: #Name or @AutomationId (* wildcards), Type#Name, Type[n] or \"exact text\".")] string? query = null,
        [Description("Type name, e.g. Button or TextBox.")] string? type = null,
        [Description("Match the type exactly instead of including derived types.")] bool exact = false,
        [Description("x:Name, with * wildcards.")] string? name = null,
        [Description("AutomationProperties.AutomationId, with * wildcards.")] string? automationId = null,
        [Description("Displayed text contains this, case-insensitive.")] string? text = null,
        [Description("Property path to test, e.g. IsEnabled or DataContext.Name.")] string? property = null,
        [Description("Value the property must equal; omit to require only that the property exists.")] string? value = null,
        [Description("Only elements whose IsVisible is true.")] bool visibleOnly = false,
        [Description("Search under this element only.")] string? root = null,
        [Description("visual (default) or logical.")] string? tree = null,
        [Description("Maximum matches, default 50.")] int? max = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "find_elements", new ToolArguments().Add("query", query).Add("type", type).Add("exact", exact).Add("name", name).Add("automationId", automationId).Add("text", text).Add("property", property).Add("value", value).Add("visibleOnly", visibleOnly).Add("root", root).Add("tree", tree).Add("max", max), cancellationToken);

    [McpServerTool(Name = "element_at", ReadOnly = true), Description("The element under a point and its ancestor chain: x,y in screen pixels, or in DIPs relative to element=, or mouse=true for the element under the cursor right now.")]
    public static Task<string> ElementAt(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("X coordinate.")] double? x = null,
        [Description("Y coordinate.")] double? y = null,
        [Description("Make x,y relative to this element.")] string? element = null,
        [Description("Use the current mouse position.")] bool mouse = false,
        [Description("Answer the template part hit instead of its owning control.")] bool parts = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "element_at", new ToolArguments().Add("x", x).Add("y", y).Add("element", element).Add("mouse", mouse).Add("parts", parts), cancellationToken);

    [McpServerTool(Name = "get_focus", ReadOnly = true), Description("Keyboard focus per UI thread, logical focus per window, the active window and the element under the mouse.")]
    public static Task<string> GetFocus(AgentGateway gateway, [Description(Text.App)] string? app = null, CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "get_focus", new ToolArguments(), cancellationToken);
}
