using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server;

internal static class ArgumentCheck
{
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> RefuseUnknown(McpRequestHandler<CallToolRequestParams, CallToolResult> next) =>
        (context, cancellationToken) => context.MatchedPrimitive is McpServerTool tool && Unknown(tool.ProtocolTool.Name, tool.ProtocolTool.InputSchema, context.Params?.Arguments) is { } refusal
            ? ValueTask.FromResult(new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = refusal }] })
            : next(context, cancellationToken);

    public static string? Unknown(string tool, JsonElement schema, IDictionary<string, JsonElement>? arguments)
    {
        if (arguments is null || !schema.TryGetProperty("properties", out var properties))
            return null;

        var known = properties.EnumerateObject().Select(static property => property.Name).ToList();
        var unknown = arguments.Keys.Where(name => !known.Contains(name, StringComparer.Ordinal)).ToList();

        return unknown is []
            ? null
            : "ERROR InvalidArgument: " + tool + " takes no argument " + string.Join(", ", unknown.Select(static name => "'" + name + "'")) + (known is [] ? " - it takes no arguments" : " - it takes " + string.Join(", ", known)) + "\nremedy: rename the argument; an unknown one is never silently ignored, because the call would answer as if it were not there";
    }
}
