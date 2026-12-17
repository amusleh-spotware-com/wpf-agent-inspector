using System.Text.Json;

namespace WpfAgentInspector.Server.Guard;

internal sealed record HookPayload(string Event, string Tool, string Command, string FilePath, string WorkingDirectory, string SessionId)
{
    public static HookPayload Parse(string json)
    {
        using var document = JsonDocument.Parse(json.Length is 0 ? "{}" : json);
        var root = document.RootElement;
        var input = root.TryGetProperty("tool_input", out var value) && value.ValueKind is JsonValueKind.Object ? value : default;

        return new HookPayload(
            Text(root, "hook_event_name"),
            Text(root, "tool_name"),
            Text(input, "command"),
            Text(input, "file_path") is { Length: > 0 } file ? file : Text(input, "path"),
            Text(root, "cwd") is { Length: > 0 } cwd ? cwd : Directory.GetCurrentDirectory(),
            Text(root, "session_id"));
    }

    private static string Text(JsonElement element, string name) =>
        element.ValueKind is JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;
}
