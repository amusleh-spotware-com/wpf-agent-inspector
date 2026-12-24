using System.Text.Json;
using System.Text.Json.Nodes;

namespace WpfAgentInspector.Server.Install;

internal static class JsonFile
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static async Task<JsonObject?> LoadAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
            return null;

        try
        {
            return JsonNode.Parse(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false)) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static async Task SaveAsync(string path, JsonObject root, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var staging = path + ".wpf-agent-inspector.tmp";

        await File.WriteAllTextAsync(staging, root.ToJsonString(Indented), cancellationToken).ConfigureAwait(false);
        File.Move(staging, path, overwrite: true);
    }
}
