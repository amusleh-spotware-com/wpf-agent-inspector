using System.Text.Json;

namespace WpfAgentInspector.Server.Guard;

internal sealed record HookPayload(string Event, string Tool, string Command, string FilePath, string WorkingDirectory, string SessionId)
{
    public bool DryRun { get; init; }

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
            Text(root, "session_id"))
        {
            DryRun = input.ValueKind is JsonValueKind.Object && input.TryGetProperty("dryRun", out var dryRun) && dryRun.ValueKind is JsonValueKind.True,
            NestedUiFile = Paths(input, "edits").Concat(Paths(input, "files")).LastOrDefault(IsUi, string.Empty),
        };
    }

    public string NestedUiFile { get; init; } = string.Empty;

    public string UiFile => IsUi(FilePath) ? FilePath : NestedUiFile;

    public static bool IsUi(string path) =>
        path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".xaml.cs", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> Paths(JsonElement input, string name) =>
        input.ValueKind is JsonValueKind.Object && input.TryGetProperty(name, out var items) && items.ValueKind is JsonValueKind.Array
            ? items.EnumerateArray().Select(static item => Text(item, "path"))
            : [];

    private static string Text(JsonElement element, string name) =>
        element.ValueKind is JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;
}
