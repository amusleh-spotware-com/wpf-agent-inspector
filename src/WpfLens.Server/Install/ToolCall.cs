using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace WpfLens.Server.Install;

internal static class ToolCall
{
    public static async Task<int> RunAsync(string tool, string? json, TextWriter output, CancellationToken cancellationToken)
    {
        using var process = Process.Start(ServeStart()) ?? throw new InvalidOperationException("the server did not start");

        try
        {
            var transport = new StreamClientTransport(process.StandardInput.BaseStream, process.StandardOutput.BaseStream);
            await using var client = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken).ConfigureAwait(false);
            var result = await client.CallToolAsync(tool, Arguments(json), cancellationToken: cancellationToken).ConfigureAwait(false);

            foreach (var block in result.Content)
                await output.WriteLineAsync(Render(block).AsMemory(), cancellationToken).ConfigureAwait(false);

            return 0;
        }
        finally
        {
            process.Kill(entireProcessTree: true);
        }
    }

    private static ProcessStartInfo ServeStart()
    {
        var host = Environment.ProcessPath ?? "dotnet";
        var start = new ProcessStartInfo(host) { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false };

        if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(ToolCall).Assembly.Location);

        start.ArgumentList.Add("serve");
        start.Environment["WPFLENS_UPDATE"] = "0";

        return start;
    }

    private static Dictionary<string, object?> Arguments(string? json) =>
        json is { Length: > 0 }
            ? JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!.ToDictionary(static pair => pair.Key, static pair => (object?)pair.Value, StringComparer.Ordinal)
            : new Dictionary<string, object?>(StringComparer.Ordinal);

    private static string Render(ContentBlock block) => block switch
    {
        TextContentBlock text => text.Text,
        ImageContentBlock image => "[image " + image.MimeType + " " + image.DecodedData.Length.ToString(CultureInfo.InvariantCulture) + " bytes]",
        _ => "[" + block.Type + "]",
    };
}
