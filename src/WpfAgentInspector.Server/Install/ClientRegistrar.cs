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

internal sealed record AssetState(bool SkillInstalled, bool SkillCurrent, bool GuardInstalled, bool GuardCurrent, bool GuardStrict);

internal static class ClientRegistrar
{
    public const string ServerName = "wpf-agent-inspector";

    private const string MissingEntry =
        "\n  this file has no " + ServerName + " entry - run: wpf-agent-inspector install. If install did write it, a running session removed it again: close every Claude Code session and run install once more";

    public static IReadOnlyList<ClientTarget> Known() =>
    [
        new(EntryWriter.ClaudeCode, Path.Combine(ClaudeConfigDirectory() ?? UpdateSettings.Home(), ".claude.json")),
        new("cursor", Path.Combine(UpdateSettings.Home(), ".cursor", "mcp.json")),
        new("vscode", Path.Combine(RoamingAppData(), "Code", "User", "mcp.json"), "servers"),
        new("windsurf", Path.Combine(UpdateSettings.Home(), ".codeium", "windsurf", "mcp_config.json")),
    ];

    public static async Task<InstallAnswer> RegisterAsync(string? client, RegistrationTarget registration, InstallTools tools, CancellationToken cancellationToken) =>
        registration is { Url: not null, Token: null or "" }
            ? new("--remote needs --token: the remote server answers 401 to every request without it", 0)
            : await ChangeAsync(client, target => Added(target, registration), tools, cancellationToken).ConfigureAwait(false);

    public static async Task<InstallAnswer> UnregisterAsync(string? client, string name, InstallTools tools, CancellationToken cancellationToken)
    {
        var answer = await ChangeAsync(client, _ => new(name, null), tools, cancellationToken).ConfigureAwait(false);

        return name == ServerName && await RemoveGuardAsync(cancellationToken).ConfigureAwait(false) is { } guard
            ? answer with { Text = answer.Text + "\n" + guard }
            : answer;
    }

    public static async Task<string> InstallSkillAsync(CancellationToken cancellationToken)
    {
        var target = SkillPath();

        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await File.WriteAllTextAsync(target, SkillAsset.Read(), cancellationToken).ConfigureAwait(false);

        return "installed skill -> " + target;
    }

    public static async Task<string> InstallGuardAsync(bool strict, CancellationToken cancellationToken)
    {
        var target = SettingsPath();
        var existing = await JsonFile.LoadAsync(target, cancellationToken).ConfigureAwait(false);

        if (existing is null && File.Exists(target))
            return "skipped guard hooks (not valid JSON, left untouched: " + target + ")";

        await JsonFile.SaveAsync(target, GuardHooks.Installed(existing ?? [], strict), cancellationToken).ConfigureAwait(false);

        return "installed " + GuardHooks.Outcome(existing, strict) + " -> " + target;
    }

    public static async Task<string> DescribeAsync(ClientTarget target, CancellationToken cancellationToken)
    {
        var state = await StateAsync(target, cancellationToken).ConfigureAwait(false);

        return "client " + target.Name + " " + state + "  " + target.ConfigPath
            + (target.Name is EntryWriter.ClaudeCode && state is ClientState.NotFound or ClientState.NotRegistered ? MissingEntry : string.Empty);
    }

    private static async Task<ClientState> StateAsync(ClientTarget target, CancellationToken cancellationToken)
    {
        if (!File.Exists(target.ConfigPath))
            return ClientState.NotFound;

        return await JsonFile.LoadAsync(target.ConfigPath, cancellationToken).ConfigureAwait(false) switch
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
        var settings = await JsonFile.LoadAsync(SettingsPath(), cancellationToken).ConfigureAwait(false);
        var current = installed && string.Equals(await File.ReadAllTextAsync(skill, cancellationToken).ConfigureAwait(false), SkillAsset.Read(), StringComparison.Ordinal);

        return new AssetState(installed, current, GuardHooks.IsPresent(settings), settings is not null && GuardHooks.IsCurrent(settings), GuardHooks.IsStrict(settings));
    }

    public static async Task<string?> RefreshAsync(CancellationToken cancellationToken)
    {
        var state = await AssetsAsync(cancellationToken).ConfigureAwait(false);
        var lines = new List<string>(2);

        if (state is { SkillInstalled: true, SkillCurrent: false })
            lines.Add(await InstallSkillAsync(cancellationToken).ConfigureAwait(false));

        if (state is { GuardInstalled: true, GuardCurrent: false })
            lines.Add(await RefreshGuardAsync(cancellationToken).ConfigureAwait(false));

        return lines.Count is 0 ? null : string.Join('\n', lines);
    }

    public static string SkillPath() => Path.Combine(ClaudeDirectory(), "skills", ServerName, "SKILL.md");

    public static string SettingsPath() => Path.Combine(ClaudeDirectory(), "settings.json");

    private static IEnumerable<ClientTarget> Select(string? client) =>
        client is { Length: > 0 }
            ? Known().Where(target => target.Name.Equals(client, StringComparison.OrdinalIgnoreCase))
            : Known().Where(static target => File.Exists(target.ConfigPath) || Directory.Exists(Path.GetDirectoryName(target.ConfigPath)));

    private static EntryChange Added(ClientTarget target, RegistrationTarget registration) =>
        new(registration.Name, registration.Url is { } url ? ServerEntries.Remote(target.Name, url, registration.Token!) : ServerEntries.Local(), registration.Url);

    private static async Task<InstallAnswer> ChangeAsync(string? client, Func<ClientTarget, EntryChange> change, InstallTools tools, CancellationToken cancellationToken)
    {
        var writes = new List<EntryWriter.EntryWrite>();

        foreach (var target in Select(client))
            writes.Add(await EntryWriter.WriteAsync(target, change(target), tools, cancellationToken).ConfigureAwait(false));

        return await EntryWriter.ConfirmAsync(writes, tools.Settle, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<string?> RemoveGuardAsync(CancellationToken cancellationToken)
    {
        var path = SettingsPath();

        if (await JsonFile.LoadAsync(path, cancellationToken).ConfigureAwait(false) is not { } root || !GuardHooks.IsPresent(root))
            return null;

        await JsonFile.SaveAsync(path, GuardHooks.Uninstalled(root), cancellationToken).ConfigureAwait(false);

        return "removed guard hooks from " + path;
    }

    private static async Task<string> RefreshGuardAsync(CancellationToken cancellationToken)
    {
        var path = SettingsPath();

        if (await JsonFile.LoadAsync(path, cancellationToken).ConfigureAwait(false) is not { } root)
            return "skipped guard hooks (cannot read " + path + ")";

        await JsonFile.SaveAsync(path, GuardHooks.Refreshed(root), cancellationToken).ConfigureAwait(false);

        return "refreshed " + GuardHooks.Outcome(root, GuardHooks.IsStrict(root)) + " -> " + path;
    }

    private static string RoamingAppData() =>
        Environment.GetEnvironmentVariable("WPF_AGENT_INSPECTOR_HOME") is { Length: > 0 } home
            ? Path.Combine(home, "AppData", "Roaming")
            : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    private static string ClaudeDirectory() => ClaudeConfigDirectory() ?? Path.Combine(UpdateSettings.Home(), ".claude");

    private static string? ClaudeConfigDirectory() =>
        Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR")?.Trim() is { Length: > 0 } directory ? Path.GetFullPath(directory) : null;
}
