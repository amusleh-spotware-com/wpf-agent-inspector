using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class WatchTools
{
    [McpServerTool(Name = "watch_property"), Description("Record every change of one property, so a state that comes and goes between two calls - a spinner, a flash of an error - is not missed: action=start with element= and name=, act, then action=read lists each change as old -> new with its value source and the app method that made it. name= is a dependency property (Visibility, Grid.Row) or a view-model property of the element's DataContext. Several watches run at once; action=stop ends them, and a watch ends by itself when its element is unloaded; the start answer says when that may not happen. Past 250 changes a second most lines say caller=skipped. Replaces polling get_property.")]
    public static Task<string> WatchProperty(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("Element: eN id, #Name, @AutomationId, TypeName, TypeName#Name, TypeName[n] (0-based) or \"exact text\". Omitted: the main window for start, every watch for read and stop.")] string? element = null,
        [Description("Dependency property, or a property path on the element or its DataContext, e.g. IsBusy. Required for start; narrows read and stop.")] string? name = null,
        [Description("start, read (default) or stop.")] string? action = null,
        [Description("With action=read, only changes after this sequence number.")] int? since = null,
        [Description("With action=read, the newest N changes, default 100.")] int? max = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "watch_property", new ToolArguments().Add("element", element).Add("name", name).Add("action", action).Add("since", since).Add("max", max), cancellationToken);
}
