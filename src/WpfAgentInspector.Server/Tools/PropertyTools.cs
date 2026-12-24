using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class PropertyTools
{
    [McpServerTool(Name = "get_properties", ReadOnly = true), Description("Every property of an element with its current value and value source (Local, Style, Template, Inherited, DefaultStyle, Default...) plus +Binding(path status), +Animated, +Coerced. By default only properties that are not at their default; all=true lists every one, filter= narrows by name. Attached properties set on it (Grid.Row) are included.")]
    public static Task<string> GetProperties(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description(Text.Element)] string? element = null,
        [Description("Name contains this, case-insensitive; a comma-separated list keeps a name that contains any entry.")] string? filter = null,
        [Description("Include default-valued and plain CLR properties.")] bool all = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "get_properties", new ToolArguments().Add("element", element).Add("filter", filter).Add("all", all), cancellationToken);

    [McpServerTool(Name = "get_property", ReadOnly = true), Description("One property in depth: type, value, value source, metadata default, full binding detail (path, mode, trigger, status, source, resolved source, converter, validation errors) and the members of an object value. name= takes a path that delves into values: DataContext.Customer.Name, Items[0], Grid.Row. explain=true walks the binding from its source hop by hop and shows which path segment is null, missing or throws.")]
    public static Task<string> GetProperty(
        AgentGateway gateway,
        [Description("Property name or path.")] string name,
        [Description(Text.App)] string? app = null,
        [Description(Text.Element)] string? element = null,
        [Description("Walk the binding hop by hop: source object, the value of every path segment, converter, fallback, target value.")] bool explain = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "get_property", new ToolArguments().Add("element", element).Add("name", name).Add("explain", explain), cancellationToken);

    [McpServerTool(Name = "set_property"), Description("Change a property in the live app and answer its new value and source. value= is converted the way XAML converts it (Red, #FF0078D4, 4,2,4,2, Collapsed, True, 12.5), or {Binding Path}, {DynamicResource Key}, {StaticResource Key}, null, or an eN element id. clear=true removes the local value so styles and inheritance apply again; revert=true undoes this tool's edits of that property, restoring the exact original value, binding or resource reference.")]
    public static Task<string> SetProperty(
        AgentGateway gateway,
        [Description("Property name or path.")] string name,
        [Description(Text.App)] string? app = null,
        [Description(Text.Element)] string? element = null,
        [Description("New value as XAML would write it.")] string? value = null,
        [Description("Clear the local value instead of setting one.")] bool clear = false,
        [Description("Restore the value the property had before the first set_property on it.")] bool revert = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "set_property", new ToolArguments().Add("element", element).Add("name", name).Add("value", value).Add("clear", clear).Add("revert", revert), cancellationToken);

    [McpServerTool(Name = "binding_errors", ReadOnly = true), Description("Broken bindings: every binding in the live tree whose status is PathError or UpdateSourceError or that has validation errors, plus the System.Windows.Data errors traced since the agent started, those of one shape folded to the newest example with xN. The first line has the true totals and what is not listed. Use instead of reading the debugger output window.")]
    public static Task<string> BindingErrors(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("Most lines to list, live bindings first; default 30.")] int? max = null,
        [Description("List every traced line, unfolded and uncapped.")] bool verbose = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "binding_errors", new ToolArguments().Add("max", max).Add("verbose", verbose), cancellationToken);
}
