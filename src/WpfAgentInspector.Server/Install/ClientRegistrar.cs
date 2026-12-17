using System.Text.Json;
using System.Text.Json.Nodes;
using WpfAgentInspector.Server.Updates;

namespace WpfAgentInspector.Server.Install;

internal sealed record ClientTarget(string Name, string ConfigPath, string ServersKey = "mcpServers");

internal enum ClientState
{
    NotFound,
    Invalid,
    NotRegistered,
    Registered,
}

internal sealed record AssetState(bool SkillInstalled, bool SkillCurrent, bool GuardInstalled, bool GuardCurrent);

internal static class ClientRegistrar
{
    public const string ServerName = "wpf-agent-inspector";
    public const string GuardCommand = "wpf-agent-inspector guard";
    private const string ClaudeCode = "claude-code";

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static IReadOnlyList<ClientTarget> Known() =>
    [
        new(ClaudeCode, Path.Combine(ClaudeConfigDirectory() ?? UpdateSettings.Home(), ".claude.json")),
        new("cursor", Path.Combine(UpdateSettings.Home(), ".cursor", "mcp.json")),
        new("vscode", Path.Combine(RoamingAppData(), "Code", "User", "mcp.json"), "servers"),
        new("windsurf", Path.Combine(UpdateSettings.Home(), ".codeium", "windsurf", "mcp_config.json")),
    ];

    public static async Task<string> RegisterAsync(string? client, RegistrationTarget registration, CancellationToken cancellationToken)
    {
        if (registration is { Url: not null, Token: null or "" })
            return "--remote needs --token: the remote server answers 401 to every request without it";

        var lines = new List<string>();

        foreach (var target in Select(client))
            lines.Add(await ApplyAsync(target, registration, cancellationToken).ConfigureAwait(false));

        return lines.Count is 0 ? "no MCP clients matched" : string.Join('\n', lines);
    }

    public static async Task<string> UnregisterAsync(string? client, string name, CancellationToken cancellationToken)
    {
        var lines = new List<string>();

        foreach (var target in Select(client))
            lines.Add(await RemoveAsync(target, name, cancellationToken).ConfigureAwait(false));

        if (name == ServerName && await RemoveGuardAsync(cancellationToken).ConfigureAwait(false) is { } guard)
            lines.Add(guard);

        return lines.Count is 0 ? "no MCP clients matched" : string.Join('\n', lines);
    }

    public static async Task<string> InstallSkillAsync(CancellationToken cancellationToken)
    {
        var target = SkillPath();

        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await File.WriteAllTextAsync(target, SkillAsset.Read(), cancellationToken).ConfigureAwait(false);

        return "installed skill -> " + target;
    }

    public static async Task<string> InstallGuardAsync(CancellationToken cancellationToken)
    {
        var target = SettingsPath();
        var existing = await LoadAsync(target, cancellationToken).ConfigureAwait(false);

        if (existing is null && File.Exists(target))
            return "skipped guard hooks (not valid JSON, left untouched: " + target + ")";

        await SaveAsync(target, Guarded(existing ?? []), cancellationToken).ConfigureAwait(false);

        return "installed guard hooks -> " + target;
    }

    public static async Task<ClientState> StateAsync(ClientTarget target, CancellationToken cancellationToken)
    {
        if (!File.Exists(target.ConfigPath))
            return ClientState.NotFound;

        return await LoadAsync(target.ConfigPath, cancellationToken).ConfigureAwait(false) switch
        {
            null => ClientState.Invalid,
            var root when root[target.ServersKey] is JsonObject servers && servers.ContainsKey(ServerName) => ClientState.Registered,
            _ => ClientState.NotRegistered,
        };
    }

    public static async Task<AssetState> AssetsAsync(CancellationToken cancellationToken)
    {
        var skill = SkillPath();
        var installed = File.Exists(skill);
        var settings = await LoadAsync(SettingsPath(), cancellationToken).ConfigureAwait(false);
        var current = installed && string.Equals(await File.ReadAllTextAsync(skill, cancellationToken).ConfigureAwait(false), SkillAsset.Read(), StringComparison.Ordinal);

        return new AssetState(installed, current, GuardPresent(settings), settings is not null && GuardCurrent(settings));
    }

    public static async Task<string?> RefreshAsync(CancellationToken cancellationToken)
    {
        var state = await AssetsAsync(cancellationToken).ConfigureAwait(false);
        var lines = new List<string>(2);

        if (state is { SkillInstalled: true, SkillCurrent: false })
            lines.Add(await InstallSkillAsync(cancellationToken).ConfigureAwait(false));

        if (state is { GuardInstalled: true, GuardCurrent: false })
            lines.Add(await InstallGuardAsync(cancellationToken).ConfigureAwait(false));

        return lines.Count is 0 ? null : string.Join('\n', lines);
    }

    public static string SkillPath() => Path.Combine(ClaudeDirectory(), "skills", ServerName, "SKILL.md");

    public static string SettingsPath() => Path.Combine(ClaudeDirectory(), "settings.json");

    public static JsonObject Guarded(JsonObject root)
    {
        var updated = (JsonObject)root.DeepClone();

        if (updated["hooks"] is not JsonObject hooks)
            updated["hooks"] = hooks = [];

        hooks["PreToolUse"] = Appended(hooks["PreToolUse"] as JsonArray, Entry("Bash|PowerShell|mcp__.*([Cc]omputer|[Ss]creenshot|[Cc]ua|[Cc]apture).*", GuardCommand));
        hooks["PostToolUse"] = Appended(hooks["PostToolUse"] as JsonArray, Entry("Bash|PowerShell|Edit|Write|MultiEdit|mcp__.*__(edit_text|write_text|xaml_.*|replace_symbol.*)", GuardCommand + " --post"));
        hooks["SessionStart"] = Appended(hooks["SessionStart"] as JsonArray, Entry("startup|resume|clear|compact", GuardCommand + " --session"));

        return updated;
    }

    private static IEnumerable<ClientTarget> Select(string? client) =>
        client is { Length: > 0 }
            ? Known().Where(target => target.Name.Equals(client, StringComparison.OrdinalIgnoreCase))
            : Known().Where(static target => File.Exists(target.ConfigPath) || Directory.Exists(Path.GetDirectoryName(target.ConfigPath)));

    private static async Task<string> ApplyAsync(ClientTarget target, RegistrationTarget registration, CancellationToken cancellationToken)
    {
        var root = File.Exists(target.ConfigPath) ? await LoadAsync(target.ConfigPath, cancellationToken).ConfigureAwait(false) : [];

        if (root is null)
            return "skipped " + target.Name + " (not valid JSON: " + target.ConfigPath + ")";

        if (root[target.ServersKey] is not JsonObject servers)
            root[target.ServersKey] = servers = [];

        servers[registration.Name] = registration.Url is { } url ? ServerEntries.Remote(target.Name, url, registration.Token!) : ServerEntries.Local();
        await SaveAsync(target.ConfigPath, root, cancellationToken).ConfigureAwait(false);

        return registration.Url is null
            ? "registered " + target.Name + " -> " + target.ConfigPath
            : "registered " + registration.Name + " (" + registration.Url + ") with " + target.Name + " -> " + target.ConfigPath;
    }

    private static async Task<string> RemoveAsync(ClientTarget target, string name, CancellationToken cancellationToken)
    {
        if (await LoadAsync(target.ConfigPath, cancellationToken).ConfigureAwait(false) is not { } root || root[target.ServersKey] is not JsonObject servers || !servers.Remove(name))
            return "skipped " + target.Name + " (not registered)";

        await SaveAsync(target.ConfigPath, root, cancellationToken).ConfigureAwait(false);

        return "removed " + name + " from " + target.Name;
    }

    private static async Task<string?> RemoveGuardAsync(CancellationToken cancellationToken)
    {
        var path = SettingsPath();

        if (await LoadAsync(path, cancellationToken).ConfigureAwait(false) is not { } root || !GuardPresent(root))
            return null;

        var updated = (JsonObject)root.DeepClone();

        foreach (var (name, value) in ((JsonObject)updated["hooks"]!).ToArray())
            ((JsonObject)updated["hooks"]!)[name] = value is JsonArray entries ? new JsonArray([.. entries.Where(static entry => !IsGuard(entry)).Select(static entry => entry!.DeepClone())]) : value?.DeepClone();

        await SaveAsync(path, updated, cancellationToken).ConfigureAwait(false);

        return "removed guard hooks from " + path;
    }

    private static JsonArray Appended(JsonArray? existing, JsonObject entry) =>
        [.. existing?.Where(static item => !IsGuard(item)).Select(static item => item!.DeepClone()) ?? [], entry];

    private static JsonObject Entry(string matcher, string command) => new()
    {
        ["matcher"] = matcher,
        ["hooks"] = new JsonArray(new JsonObject { ["type"] = "command", ["command"] = command, ["timeout"] = 15 }),
    };

    private static bool IsGuard(JsonNode? entry) =>
        entry is JsonObject matcher
        && matcher["hooks"] is JsonArray hooks
        && hooks.Any(static hook => hook?["command"]?.GetValue<string>().StartsWith(GuardCommand, StringComparison.Ordinal) is true);

    private static bool GuardPresent(JsonObject? root) =>
        root?["hooks"] is JsonObject hooks && hooks.Any(static pair => pair.Value is JsonArray entries && entries.Any(IsGuard));

    private static bool GuardCurrent(JsonObject root) =>
        string.Equals(root.ToJsonString(Indented), Guarded(root).ToJsonString(Indented), StringComparison.Ordinal);

    private static async Task<JsonObject?> LoadAsync(string path, CancellationToken cancellationToken)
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

    private static async Task SaveAsync(string path, JsonObject root, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var staging = path + ".wpf-agent-inspector.tmp";

        await File.WriteAllTextAsync(staging, root.ToJsonString(Indented), cancellationToken).ConfigureAwait(false);
        File.Move(staging, path, overwrite: true);
    }

    private static string RoamingAppData() =>
        Environment.GetEnvironmentVariable("WPF_AGENT_INSPECTOR_HOME") is { Length: > 0 } home
            ? Path.Combine(home, "AppData", "Roaming")
            : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    private static string ClaudeDirectory() => ClaudeConfigDirectory() ?? Path.Combine(UpdateSettings.Home(), ".claude");

    private static string? ClaudeConfigDirectory() =>
        Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR")?.Trim() is { Length: > 0 } directory ? Path.GetFullPath(directory) : null;
}
