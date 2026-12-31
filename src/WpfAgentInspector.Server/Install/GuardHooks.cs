using System.Text.Json.Nodes;

namespace WpfAgentInspector.Server.Install;

internal static class GuardHooks
{
    public const string Command = "wpf-agent-inspector guard";
    public const string StrictCommand = Command + " --strict";

    public static JsonObject Installed(JsonObject root, bool strict)
    {
        var updated = (JsonObject)root.DeepClone();

        if (updated["hooks"] is not JsonObject hooks)
            updated["hooks"] = hooks = [];

        foreach (var (name, entry) in Entries(strict))
            Replace(hooks, name, entry);

        return updated;
    }

    public static JsonObject Refreshed(JsonObject root)
    {
        var updated = (JsonObject)root.DeepClone();

        if (updated["hooks"] is not JsonObject hooks)
            return updated;

        foreach (var (name, entry) in Entries(IsStrict(root)))
        {
            if (HasOurs(hooks[name]))
                Replace(hooks, name, entry);
        }

        return updated;
    }

    public static JsonObject Uninstalled(JsonObject root)
    {
        var updated = (JsonObject)root.DeepClone();

        if (updated["hooks"] is not JsonObject hooks)
            return updated;

        foreach (var name in hooks.Select(static pair => pair.Key).ToArray())
            Replace(hooks, name, null);

        return updated;
    }

    public static bool IsPresent(JsonObject? root) => Commands(root).Any();

    public static bool IsStrict(JsonObject? root) => Commands(root).Contains(StrictCommand, StringComparer.Ordinal);

    public static bool Denies(JsonObject? root) => Commands(root).Any(static command => command is Command or StrictCommand);

    public static bool IsCurrent(JsonObject root) =>
        string.Equals(root.ToJsonString(), Refreshed(root).ToJsonString(), StringComparison.Ordinal);

    public static string Outcome(JsonObject? before, bool strict) => (strict, Denies(before)) switch
    {
        (true, _) => "guard reminders and the strict hook that denies screen-capture commands",
        (false, true) => "guard reminders and removed the hook that denied commands (install --guard-strict adds it back)",
        _ => "guard reminders",
    };

    private static Dictionary<string, JsonObject?> Entries(bool strict) => new(StringComparer.Ordinal)
    {
        ["PreToolUse"] = strict ? Entry("Bash|PowerShell", StrictCommand) : null,
        ["PostToolUse"] = Entry("Bash|PowerShell|Edit|Write|MultiEdit|mcp__.*__(edit_text|write_text|xaml_(set|add|remove)_.*|replace_symbol.*|(re)?build(_(project|solution|start|app))*)|mcp__.*wpf-agent-inspector.*__(launch|attach)", Command + " --post"),
        ["SessionStart"] = Entry("startup|resume|clear|compact", Command + " --session"),
    };

    private static void Replace(JsonObject hooks, string name, JsonObject? entry)
    {
        if (entry is null && !HasOurs(hooks[name]))
            return;

        List<JsonNode?> kept = [.. (hooks[name] as JsonArray)?.Select(WithoutOurs).Where(static item => item is not null) ?? []];

        if (entry is not null)
            kept.Add(entry);

        if (kept is [])
            hooks.Remove(name);
        else
            hooks[name] = new JsonArray([.. kept]);
    }

    private static JsonNode? WithoutOurs(JsonNode? entry)
    {
        if (entry is not JsonObject matcher || !Ours(entry).Any())
            return entry?.DeepClone();

        JsonNode?[] foreign = [.. matcher["hooks"]!.AsArray().Where(static hook => CommandOf(hook) is null).Select(static hook => hook?.DeepClone())];
        var kept = (JsonObject)matcher.DeepClone();

        kept["hooks"] = new JsonArray(foreign);

        return foreign is [] ? null : kept;
    }

    private static JsonObject Entry(string matcher, string command) => new()
    {
        ["matcher"] = matcher,
        ["hooks"] = new JsonArray(new JsonObject { ["type"] = "command", ["command"] = command, ["timeout"] = 15 }),
    };

    private static IEnumerable<string> Commands(JsonObject? root) =>
        root?["hooks"] is JsonObject hooks ? hooks.Select(static pair => pair.Value).OfType<JsonArray>().SelectMany(static entries => entries.SelectMany(Ours)) : [];

    private static bool HasOurs(JsonNode? entries) => entries is JsonArray items && items.Any(static item => Ours(item).Any());

    private static IEnumerable<string> Ours(JsonNode? entry) =>
        entry is JsonObject matcher && matcher["hooks"] is JsonArray hooks ? hooks.Select(CommandOf).OfType<string>() : [];

    private static string? CommandOf(JsonNode? hook) =>
        hook is JsonObject fields && fields["command"] is JsonValue value && value.TryGetValue<string>(out var command) && IsOurs(command) ? command : null;

    private static bool IsOurs(string command) => command is Command || command.StartsWith(Command + " ", StringComparison.Ordinal);
}
