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

        return AllKnown(properties, arguments) ? null : Refusal(tool, properties, arguments);
    }

    private static string Refusal(string tool, JsonElement properties, IDictionary<string, JsonElement> arguments)
    {
        var known = properties.EnumerateObject().Select(static property => property.Name).ToList();
        var unknown = arguments.Keys.Where(name => !known.Contains(name, StringComparer.Ordinal)).Select(static name => "'" + name + "'");

        return "ERROR InvalidArgument: " + tool + " takes no argument " + string.Join(", ", unknown) + (known is [] ? " - it takes no arguments" : " - it takes " + string.Join(", ", known)) + "\nremedy: rename the argument; an unknown one is never silently ignored, because the call would answer as if it were not there";
    }

    private static bool AllKnown(JsonElement properties, IDictionary<string, JsonElement> arguments)
    {
        if (arguments is not Dictionary<string, JsonElement> concrete)
            return arguments.Keys.All(name => properties.TryGetProperty(name, out _));

        foreach (var name in concrete.Keys)
        {
            if (!properties.TryGetProperty(name, out _))
                return false;
        }

        return true;
    }
}
