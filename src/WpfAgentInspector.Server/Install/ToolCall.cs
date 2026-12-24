using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace WpfAgentInspector.Server.Install;

internal static class ToolCall
{
    public static async Task<int> RunAsync(ToolRequest request, TextWriter output, CancellationToken cancellationToken)
    {
        var arguments = Arguments(request.Json);

        if (arguments.Problem is { } problem)
        {
            await output.WriteLineAsync(problem.AsMemory(), cancellationToken).ConfigureAwait(false);

            return InvalidArguments;
        }

        if (request.Url is null or "" && StartsARecording(request.Tool, arguments.Values))
        {
            await output.WriteLineAsync(NothingToRecord.AsMemory(), cancellationToken).ConfigureAwait(false);

            return InvalidArguments;
        }

        return request.Url is { Length: > 0 }
            ? await RemoteOnceAsync(request, arguments.Values, output, cancellationToken).ConfigureAwait(false)
            : await ServeOnceAsync(request, arguments.Values, output, cancellationToken).ConfigureAwait(false);
    }

    private static ParsedArguments Arguments(string? json)
    {
        if (json is not { Length: > 0 })
            return new([with(StringComparer.Ordinal)], null);

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json) is { } values
                ? new(values.ToDictionary(static pair => pair.Key, static pair => (object?)pair.Value, StringComparer.Ordinal), null)
                : new([], InvalidJson("null"));
        }
        catch (JsonException exception)
        {
            return new([], InvalidJson(exception.Message));
        }
    }

    private static string Render(ContentBlock block) => block switch
    {
        TextContentBlock text => text.Text,
        ImageContentBlock image => "[image " + image.MimeType + " " + image.DecodedData.Length.ToString(CultureInfo.InvariantCulture) + " bytes]",
        _ => "[" + block.Type + "]",
    };

    private static async Task CallAsync(IClientTransport transport, ToolRequest request, Dictionary<string, object?> arguments, TextWriter output, CancellationToken cancellationToken)
    {
        await using var client = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken).ConfigureAwait(false);
        var result = await client.CallToolAsync(request.Tool, arguments, cancellationToken: cancellationToken).ConfigureAwait(false);

        foreach (var block in result.Content)
        {
            await output.WriteLineAsync(Render(block).AsMemory(), cancellationToken).ConfigureAwait(false);

            if (block is ImageContentBlock image && request.Save is { Length: > 0 } save)
                await SaveAsync(save, image, output, cancellationToken).ConfigureAwait(false);
        }
    }

    private static string InvalidJson(string reason) =>
            "ERROR InvalidArgument: --json is not a JSON object (" + reason + ")\nremedy: pass the arguments as one JSON object, e.g. --json '{\"app\":\"MyApp\"}' - in PowerShell write the quotes as \\\" or use a here-string";

    private static bool StartsARecording(string tool, Dictionary<string, object?> arguments) =>
        tool is "record" && arguments.GetValueOrDefault("action") is JsonElement { ValueKind: JsonValueKind.String } action && "start".Equals(action.GetString(), StringComparison.OrdinalIgnoreCase);

    private const string NothingToRecord =
        "ERROR InvalidArgument: 'call' runs one tool and exits, so there is nothing it could record\nremedy: record through a running MCP server (wpf-agent-inspector serve); 'call record' can still replay an exported file with action=replay path=<file>.json";

    private const int InvalidArguments = 2;

    private sealed record ParsedArguments(Dictionary<string, object?> Values, string? Problem);

    private static async Task<int> ServeOnceAsync(ToolRequest request, Dictionary<string, object?> arguments, TextWriter output, CancellationToken cancellationToken)
    {
        Native.StdHandles.StopInheritance();

        await using var server = new InProcessServer();

        await CallAsync(server.ClientTransport(), request, arguments, output, cancellationToken).ConfigureAwait(false);

        return 0;
    }

    private static async Task<int> RemoteOnceAsync(ToolRequest request, Dictionary<string, object?> arguments, TextWriter output, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var endpoint))
        {
            await output.WriteLineAsync(("ERROR RemoteUnavailable: '" + request.Url + "' is not an absolute URL\nremedy: pass --url http://<vm>:5590/mcp").AsMemory(), cancellationToken).ConfigureAwait(false);

            return RemoteFailed;
        }

        var options = new HttpClientTransportOptions { Endpoint = endpoint, AdditionalHeaders = request.Token is { Length: > 0 } token ? new Dictionary<string, string>(StringComparer.Ordinal) { ["Authorization"] = Remote.RemoteToken.Header(token) } : null };

        try
        {
            await CallAsync(new HttpClientTransport(options), request, arguments, output, cancellationToken).ConfigureAwait(false);

            return 0;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or ModelContextProtocol.McpException)
        {
            await output.WriteLineAsync(("ERROR RemoteUnavailable: " + endpoint + " answered " + ((exception as HttpRequestException)?.StatusCode?.ToString() ?? exception.Message) + "\nremedy: check the guest server runs (wpf-agent-inspector guest in the VM) and pass its --token").AsMemory(), cancellationToken).ConfigureAwait(false);

            return RemoteFailed;
        }
    }

    private const int RemoteFailed = 3;

    internal sealed record ToolRequest(string Tool, string? Json, string? Url, string? Token, string? Save = null);

    private static async Task SaveAsync(string path, ImageContentBlock image, TextWriter output, CancellationToken cancellationToken)
    {
        var full = Path.GetFullPath(path);

        await File.WriteAllBytesAsync(full, image.DecodedData.ToArray(), cancellationToken).ConfigureAwait(false);
        await output.WriteLineAsync(("saved " + full).AsMemory(), cancellationToken).ConfigureAwait(false);
    }
}
