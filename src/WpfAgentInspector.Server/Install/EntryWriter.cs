using System.Text.Json.Nodes;

namespace WpfAgentInspector.Server.Install;

internal static class EntryWriter
{
    public const string ClaudeCode = "claude-code";

    public static async Task<EntryWrite> WriteAsync(ClientTarget target, EntryChange change, InstallTools tools, CancellationToken cancellationToken)
    {
        var root = await JsonFile.LoadAsync(target.ConfigPath, cancellationToken).ConfigureAwait(false);

        if (root is null && File.Exists(target.ConfigPath))
            return new(target, change, "skipped " + target.Name + " (not valid JSON: " + target.ConfigPath + ")", Written: false);

        if (change.HoldsIn(root, target.ServersKey))
            return new(target, change, change.Adds ? Done(target, change) + " (already there)" : "skipped " + target.Name + " (not registered)", Written: false);

        var problem = await AskClaudeAsync(target, change, root, tools.Claude, cancellationToken).ConfigureAwait(false);

        if (problem is not null)
            await EditAsync(target, change, cancellationToken).ConfigureAwait(false);

        return new(target, change, Done(target, change) + Way(target, change, problem), Written: true, await HoldsAsync(target, change, cancellationToken).ConfigureAwait(false));
    }

    public static async Task<InstallAnswer> ConfirmAsync(IReadOnlyList<EntryWrite> writes, Func<CancellationToken, Task> settle, CancellationToken cancellationToken)
    {
        if (writes.Any(static write => write.Written))
            await settle(cancellationToken).ConfigureAwait(false);

        var lines = new List<string>(writes.Count);
        var exitCode = 0;

        foreach (var write in writes)
        {
            var kept = !write.Written || (write.Kept && await HoldsAsync(write.Target, write.Change, cancellationToken).ConfigureAwait(false));

            lines.Add(kept ? write.Line : Lost(write.Target, write.Change));
            exitCode = kept ? exitCode : 1;
        }

        return new(lines is [] ? "no MCP clients matched" : string.Join('\n', lines), exitCode);
    }

    private static async Task<string?> AskClaudeAsync(ClientTarget target, EntryChange change, JsonObject? root, ClaudeCli? claude, CancellationToken cancellationToken)
    {
        var refusal = Refusal(target, change);

        if (refusal is not null || claude is null)
            return refusal ?? "no claude executable on PATH";

        var directory = Path.GetDirectoryName(target.ConfigPath)!;

        if (change.ExistsIn(root, target.ServersKey) && await claude.RunAsync(directory, ["mcp", "remove", "--scope", "user", change.Name], cancellationToken).ConfigureAwait(false) is { } kept)
            return kept;

        if (change.Command is { } command && await claude.RunAsync(directory, ["mcp", "add", "--scope", "user", change.Name, "--", .. command], cancellationToken).ConfigureAwait(false) is { } failed)
            return failed;

        return await HoldsAsync(target, change, cancellationToken).ConfigureAwait(false) ? null : "claude exited 0 and this file does not show the change";
    }

    private static string? Refusal(ClientTarget target, EntryChange change) => (target, change) switch
    {
        ({ Name: not ClaudeCode }, _) => "not Claude Code",
        (_, { Url: not null }) => "the bearer token stays off the command line",
        _ when !ClaudeCli.Accepts(change.Name) => "claude takes only letters, digits, - and _ in a name",
        _ => null,
    };

    private static async Task EditAsync(ClientTarget target, EntryChange change, CancellationToken cancellationToken)
    {
        var root = await JsonFile.LoadAsync(target.ConfigPath, cancellationToken).ConfigureAwait(false);

        if (root is null && File.Exists(target.ConfigPath))
            return;

        root ??= [];
        change.ApplyTo(root, target.ServersKey);

        await JsonFile.SaveAsync(target.ConfigPath, root, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<bool> HoldsAsync(ClientTarget target, EntryChange change, CancellationToken cancellationToken) =>
        change.HoldsIn(await JsonFile.LoadAsync(target.ConfigPath, cancellationToken).ConfigureAwait(false), target.ServersKey);

    private static string Done(ClientTarget target, EntryChange change) => change switch
    {
        { Entry: null } => "removed " + change.Name + " from " + target.Name,
        { Url: { } url } => "registered " + change.Name + " (" + url + ") with " + target.Name + " -> " + target.ConfigPath,
        _ => "registered " + target.Name + " -> " + target.ConfigPath,
    };

    private static string Way(ClientTarget target, EntryChange change, string? problem) => (target.Name, problem) switch
    {
        (not ClaudeCode, _) => string.Empty,
        (_, null) => " (through claude mcp " + (change.Adds ? "add" : "remove") + ")",
        _ => " (edited the file: " + problem + ")",
    };

    private static string Lost(ClientTarget target, EntryChange change) =>
        "NOT " + (change.Adds ? "registered " : "removed from ") + target.Name + " -> " + target.ConfigPath + ": the entry was "
        + (change.Adds ? "written and then removed again" : "removed and then written again") + " - close every "
        + (target.Name is ClaudeCode ? "Claude Code" : target.Name) + " session and run " + (change.Adds ? "install" : "uninstall") + " once more";

    internal sealed record EntryWrite(ClientTarget Target, EntryChange Change, string Line, bool Written, bool Kept = true);
}
