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
}
