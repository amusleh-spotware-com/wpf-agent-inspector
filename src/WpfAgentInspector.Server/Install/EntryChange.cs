using System.Text.Json.Nodes;

namespace WpfAgentInspector.Server.Install;

internal sealed record EntryChange(string Name, JsonObject? Entry, string? Url = null)
{
    public bool Adds => Entry is not null;

    public string[]? Command =>
        Entry?["command"] is { } command && Entry["args"] is JsonArray arguments
            ? [command.GetValue<string>(), .. arguments.Select(static argument => argument!.GetValue<string>())]
            : null;

    public bool ExistsIn(JsonObject? root, string serversKey) => root?[serversKey] is JsonObject servers && servers.ContainsKey(Name);

    public bool HoldsIn(JsonObject? root, string serversKey) =>
        Entry is null
            ? !ExistsIn(root, serversKey)
            : root?[serversKey]?[Name] is JsonObject actual && Entry.All(field => JsonNode.DeepEquals(field.Value, actual[field.Key]));

    public void ApplyTo(JsonObject root, string serversKey)
    {
        if (root[serversKey] is not JsonObject servers)
            root[serversKey] = servers = [];

        if (Entry is null)
            servers.Remove(Name);
        else
            servers[Name] = Entry.DeepClone();
    }
}
