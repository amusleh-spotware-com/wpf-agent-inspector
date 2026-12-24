using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace WpfAgentInspector.Server;

internal static class ArgumentCheck
{
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> RefuseUnknown(McpRequestHandler<CallToolRequestParams, CallToolResult> next) =>
        (context, cancellationToken) => context.MatchedPrimitive is McpServerTool tool && Unknown(tool.ProtocolTool.Name, tool.ProtocolTool.InputSchema, context.Params?.Arguments) is { } refusal
            ? BindAsync(next, context, tool.ProtocolTool, refusal, cancellationToken)
            : next(context, cancellationToken);

    public static string? Unknown(string tool, JsonElement schema, IDictionary<string, JsonElement>? arguments)
    {
        if (arguments is null || !schema.TryGetProperty("properties", out var properties))
            return null;

        return AllKnown(properties, arguments) ? null : Refusal(tool, properties, arguments);
    }

    public static CallToolResult Noted(CallToolResult result, string note)
    {
        if (result.Content.OfType<TextContentBlock>().LastOrDefault() is { } text)
            text.Text += "\n" + note;
        else
            result.Content = [.. result.Content, new TextContentBlock { Text = note }];

        return result;
    }

    private static async ValueTask<CallToolResult> BindAsync(McpRequestHandler<CallToolRequestParams, CallToolResult> next, RequestContext<CallToolRequestParams> context, Tool tool, string refusal, CancellationToken cancellationToken)
    {
        if (ArgumentAliases.Bind(tool.Name, tool.InputSchema, context.Params.Arguments!) is not { } binding)
            return new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = refusal }] };

        context.Params.Arguments = binding.Arguments;

        return Noted(await next(context, cancellationToken).ConfigureAwait(false), binding.Note);
    }

    private static string Refusal(string tool, JsonElement properties, IDictionary<string, JsonElement> arguments)
    {
        var known = properties.EnumerateObject().Select(static property => property.Name).ToList();
        var unknown = arguments.Keys.Where(name => !known.Contains(name, StringComparer.Ordinal)).Select(static name => "'" + name + "'");

        return "ERROR InvalidArgument: " + tool + " takes no argument " + string.Join(", ", unknown) + (known is [] ? " - it takes no arguments" : " - it takes " + string.Join(", ", known)) + "\nremedy: " + ArgumentHints.Remedy(tool, known, arguments.Keys);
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
