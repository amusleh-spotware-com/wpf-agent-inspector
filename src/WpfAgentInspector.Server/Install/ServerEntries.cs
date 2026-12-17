using System.Text.Json.Nodes;
using WpfAgentInspector.Server.Remote;

namespace WpfAgentInspector.Server.Install;

internal sealed record RegistrationTarget(string Name, string? Url, string? Token);

internal static class ServerEntries
{
    public static JsonObject Local() => new() { ["type"] = "stdio", ["command"] = "wpf-agent-inspector", ["args"] = new JsonArray("serve") };

    public static JsonObject Remote(string client, string url, string token)
    {
        var entry = client switch
        {
            "cursor" => new JsonObject { ["url"] = url },
            "windsurf" => new JsonObject { ["serverUrl"] = url },
            _ => new JsonObject { ["type"] = "http", ["url"] = url },
        };

        entry["headers"] = new JsonObject { ["Authorization"] = RemoteToken.Header(token) };

        return entry;
    }
}
