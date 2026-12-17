using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace WpfAgentInspector.Server.Install;

internal static class ToolCall
{
    public static async Task<int> RunAsync(string tool, string? json, TextWriter output, CancellationToken cancellationToken)
    {
        var arguments = Arguments(json);

        if (arguments.Problem is { } problem)
        {
            await output.WriteLineAsync(problem.AsMemory(), cancellationToken).ConfigureAwait(false);

            return InvalidArguments;
        }

        return await ServeOnceAsync(tool, arguments.Values, output, cancellationToken).ConfigureAwait(false);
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

    private static async Task CallAsync(Process process, string tool, Dictionary<string, object?> arguments, TextWriter output, CancellationToken cancellationToken)
    {
        var transport = new StreamClientTransport(process.StandardInput.BaseStream, process.StandardOutput.BaseStream);
        await using var client = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken).ConfigureAwait(false);
        var result = await client.CallToolAsync(tool, arguments, cancellationToken: cancellationToken).ConfigureAwait(false);

        foreach (var block in result.Content)
            await output.WriteLineAsync(Render(block).AsMemory(), cancellationToken).ConfigureAwait(false);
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

    private static async Task<int> ServeOnceAsync(string tool, Dictionary<string, object?> arguments, TextWriter output, CancellationToken cancellationToken)
    {
        Native.StdHandles.StopInheritance();

        using var process = Process.Start(ServeStart()) ?? throw new InvalidOperationException("the server did not start");

        var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);

        try
        {
            await CallAsync(process, tool, arguments, output, cancellationToken).ConfigureAwait(false);

            return 0;
        }
        finally
        {
            await StopServerAsync(process, errors).ConfigureAwait(false);
        }
    }
}
