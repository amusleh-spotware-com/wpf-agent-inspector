using System.ComponentModel;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class MethodTools
{
    [McpServerTool(Name = "list_methods", ReadOnly = true), Description("Public methods and ICommand properties of an element, or of any object reached by path= (DataContext for the view model). By default only methods declared outside the framework; all=true lists every one.")]
    public static Task<string> ListMethods(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description(Text.Element)] string? element = null,
        [Description("Property path to the object, e.g. DataContext.")] string? path = null,
        [Description("Name contains this.")] string? filter = null,
        [Description("Include framework methods.")] bool all = false,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "list_methods", new ToolArguments().Add("element", element).Add("path", path).Add("filter", filter).Add("all", all), cancellationToken);

    [McpServerTool(Name = "invoke_method"), Description("Call a method on the UI thread - on an element or on an object reached by path= - and answer its return value; naming an ICommand property executes the command after checking CanExecute. args= are converted to the parameter types the way XAML converts values.")]
    public static Task<string> InvokeMethod(
        AgentGateway gateway,
        [Description("Method or ICommand property name.")] string method,
        [Description(Text.App)] string? app = null,
        [Description(Text.Element)] string? element = null,
        [Description("Property path to the object, e.g. DataContext.")] string? path = null,
        [Description("Arguments, one per parameter.")] string[]? args = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "invoke_method", new ToolArguments().Add("element", element).Add("path", path).Add("method", method).Add("args", args), cancellationToken);
}
