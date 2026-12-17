using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class CheckTools
{
    [McpServerTool(Name = "assert", ReadOnly = true), Description("Check one condition now and answer PASS or FAIL with the expected and the actual value - and, on FAIL, a screenshot of the element. Same conditions as wait_for: the element exists, property= equals equals=, or gone=true. Use it to prove a UI change instead of reading values by eye.")]
    public static async Task<CallToolResult> Assert(
        AgentGateway gateway,
        [Description(Text.RequiredElement)] string element,
        [Description(Text.App)] string? app = null,
        [Description("Property path that must match.")] string? property = null,
        [Description("Expected value of property=, as XAML writes it.")] string? equals = null,
        [Description("Pass when the element is gone.")] bool gone = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var reply = await gateway.SendAsync(app, "assert", new ToolArguments().Add("element", element).Add("property", property).Add("equals", equals).Add("gone", gone), cancellationToken).ConfigureAwait(false);

            return reply.Binary is null
                ? new CallToolResult { Content = [new TextContentBlock { Text = reply.Text }] }
                : new CallToolResult { Content = [new TextContentBlock { Text = reply.Text }, ImageContentBlock.FromBytes(reply.Binary, "image/png")] };
        }
        catch (ServerException exception)
        {
            return new CallToolResult { Content = [new TextContentBlock { Text = exception.Render() }] };
        }
    }

    [McpServerTool(Name = "snapshot", ReadOnly = true), Description("Remember the tree under an element (default the main window) with action=take, act, then action=diff to list exactly the nodes that appeared, vanished or changed since - across several actions, unlike interact diff=true which covers one. name= keeps several snapshots apart.")]
    public static Task<string> Snapshot(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("take (default) or diff.")] string? action = null,
        [Description("Snapshot name, default last.")] string? name = null,
        [Description(Text.Element)] string? element = null,
        CancellationToken cancellationToken = default) =>
        gateway.TextAsync(app, "snapshot", new ToolArguments().Add("action", action).Add("name", name).Add("element", element), cancellationToken);
}
