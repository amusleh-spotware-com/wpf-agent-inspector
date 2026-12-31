using System.Text.Json.Nodes;

namespace WpfAgentInspector.Server.Install;

internal readonly record struct VmServer(string Name, string Url, string Client);

internal static class VmServers
{
    public const string Setup = "to get one: wpf-agent-inspector bundle --out <folder>, run guest.cmd from that folder in the VM, then run the install --remote line it prints on this machine";

    public static async Task<IReadOnlyList<VmServer>> RegisteredAsync(IEnumerable<ClientTarget> clients, CancellationToken cancellationToken)
    {
        List<VmServer> found = [];

        foreach (var client in clients)
            found.AddRange(Entries(client, await JsonFile.LoadAsync(client.ConfigPath, cancellationToken).ConfigureAwait(false)));

        return found;
    }

    public static IEnumerable<string> Describe(IReadOnlyList<VmServer> servers) => servers is []
        ? ["vm server not found (no remote entry named " + ClientRegistrar.ServerName + "* in the user settings of the clients above) - " + Setup]
        : servers.Select(static server => "vm server " + server.Name + " registered with " + server.Client + "  " + server.Url);

    private static IEnumerable<VmServer> Entries(ClientTarget client, JsonObject? root) =>
        root?[client.ServersKey] is JsonObject servers
            ? servers.Where(static entry => entry.Key.StartsWith(ClientRegistrar.ServerName, StringComparison.Ordinal))
                .Select(entry => new VmServer(entry.Key, Url(entry.Value), client.Name))
                .Where(static server => server.Url.Length > 0)
            : [];

    private static string Url(JsonNode? entry) =>
        entry is JsonObject fields && (fields["url"] ?? fields["serverUrl"]) is JsonValue value && value.TryGetValue<string>(out var url) ? url : string.Empty;
}
