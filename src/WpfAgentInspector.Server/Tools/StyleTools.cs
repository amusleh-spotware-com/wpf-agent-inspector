using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class StyleTools
{
    [McpServerTool(Name = "get_resources", ReadOnly = true), Description("Resource dictionaries along an element's chain - the element, its ancestors, merged dictionaries and the Application - with every key, value and type. key= resolves one key the way FindResource does and says which dictionary defined it; {x:Type Button} addresses an implicit style.")]
    public static Task<string> GetResources(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description(Text.Element)] string? element = null,
        [Description("Resolve this resource key.")] string? key = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "get_resources", new ToolArguments().Add("element", element).Add("key", key), cancellationToken);

    [McpServerTool(Name = "get_styles", ReadOnly = true), Description("Why an element looks the way it does: its style (key, target type, source, BasedOn chain), every setter, every style and template trigger with its condition and whether it is ACTIVE right now, the control template, data templates and the named template parts.")]
    public static Task<string> GetStyles(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description(Text.Element)] string? element = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "get_styles", new ToolArguments().Add("element", element), cancellationToken);

    [McpServerTool(Name = "set_resource"), Description("Replace a resource live - a theme brush, colour, font size, style - in the dictionary that defines it, found from element= up through its ancestors to the Application. Everything that uses the key through DynamicResource updates at once, so a theme change or a colour fix is checked without rebuilding. value is converted to the resource's type (#FF0078D4, 14, 4,2) or given as XAML (<SolidColorBrush Color=\"Red\"/>).")]
    public static Task<string> SetResource(
        AgentGateway gateway,
        [Description("Resource key; {x:Type Button} addresses an implicit style.")] string key,
        [Description("New value, converted to the resource's type, or a XAML element.")] string value,
        [Description(Text.App)] string? app = null,
        [Description("Start the dictionary search at this element; default the Application.")] string? element = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "set_resource", new ToolArguments().Add("key", key).Add("value", value).Add("element", element), cancellationToken);
}
