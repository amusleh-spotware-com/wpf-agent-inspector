using System.Diagnostics;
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

        return request.Url is { Length: > 0 }
            ? await RemoteOnceAsync(request, arguments.Values, output, cancellationToken).ConfigureAwait(false)
            : await ServeOnceAsync(request, arguments.Values, output, cancellationToken).ConfigureAwait(false);
    }

    private static ProcessStartInfo ServeStart()
    {
        var host = Environment.ProcessPath ?? "dotnet";
        var start = new ProcessStartInfo(host) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };

        if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(ToolCall).Assembly.Location);

        start.ArgumentList.Add("serve");
        start.Environment["WPF_AGENT_INSPECTOR_UPDATE"] = "0";

        return start;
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

    private static async Task StopServerAsync(Process process, Task<string> errors)
    {
        try
        {
            process.StandardInput.Close();
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
        }

        try
        {
            await process.WaitForExitAsync().WaitAsync(ServerExitGrace).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            process.Kill(entireProcessTree: false);
        }

        if (await errors.ConfigureAwait(false) is { Length: > 0 } text)
            await Console.Error.WriteAsync(text).ConfigureAwait(false);
    }

    private static string InvalidJson(string reason) =>
            "ERROR InvalidArgument: --json is not a JSON object (" + reason + ")\nremedy: pass the arguments as one JSON object, e.g. --json '{\"app\":\"MyApp\"}' - in PowerShell write the quotes as \\\" or use a here-string";

    private const int InvalidArguments = 2;
    private static readonly TimeSpan ServerExitGrace = TimeSpan.FromSeconds(10);

    private sealed record ParsedArguments(Dictionary<string, object?> Values, string? Problem);

    private static async Task<int> ServeOnceAsync(ToolRequest request, Dictionary<string, object?> arguments, TextWriter output, CancellationToken cancellationToken)
    {
        Native.StdHandles.StopInheritance();

        using var process = Process.Start(ServeStart()) ?? throw new InvalidOperationException("the server did not start");

        var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);

        try
        {
            await CallAsync(new StreamClientTransport(process.StandardInput.BaseStream, process.StandardOutput.BaseStream), request, arguments, output, cancellationToken).ConfigureAwait(false);

            return 0;
        }
        finally
        {
            await StopServerAsync(process, errors).ConfigureAwait(false);
        }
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
