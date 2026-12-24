using WpfAgentInspector.Agent.Diagnostics;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class WatchCommands
{
    private const string IndexNote = "\nnote: [index] follows the item that is there now, not a later one in its place";

    public static void Register(CommandRouter router) => router.Add("watch_property", WatchAsync);

    private static async Task<CommandResult> WatchAsync(CommandArguments arguments, CancellationToken cancellationToken) =>
        (arguments.Text("action") ?? "read").ToUpperInvariant() switch
        {
            "START" => await StartAsync(arguments, cancellationToken).ConfigureAwait(false),
            "STOP" => Stopped(PropertyWatches.Stop(await ScopeAsync(arguments, cancellationToken).ConfigureAwait(false), arguments.Text("name"))),
            "READ" => Read(arguments, await ScopeAsync(arguments, cancellationToken).ConfigureAwait(false)),
            var other => throw AgentErrors.Invalid("action", other, "start, read or stop"),
        };

    private static async Task<string?> ScopeAsync(CommandArguments arguments, CancellationToken cancellationToken) =>
        arguments.Text("element") is { Length: > 0 } selector ? Handles.Label(await ElementSelector.ResolveAsync(selector, cancellationToken).ConfigureAwait(false)) : null;

    private static async Task<CommandResult> StartAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var path = arguments.Required("name");
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);
        var since = WatchLog.Last;
        var started = await Ui.OnAsync(target, () => PropertyWatches.Start(target, path).Render(), cancellationToken).ConfigureAwait(false);

        return CommandResult.Of("watching " + started + " - act, then watch_property action=read" + (since > 0 ? " since=" + since.ToString(CultureInfo.InvariantCulture) : string.Empty) + (path.Any(static letter => letter is '[') ? IndexNote : string.Empty));
    }

    private static CommandResult Stopped(int count) =>
        CommandResult.Of("stopped " + count.ToString(CultureInfo.InvariantCulture) + " watches - recorded changes stay readable");

    private static CommandResult Read(CommandArguments arguments, string? element)
    {
        var path = arguments.Text("name");
        var limit = arguments.Integer("max", 100, 1, WatchLog.Capacity);
        var page = WatchLog.Since(arguments.Integer("since", 0, 0, int.MaxValue), element, path);
        var watches = PropertyWatches.Matching(element, path);
        var active = watches.Count is 0 ? "nothing is watched now - action=start" : "watching now: " + string.Join("; ", watches.Select(static watch => watch.Render()));

        return CommandResult.Of(string.Join("\n", [Header(page, limit), .. page.Changes.Skip(page.Changes.Count - limit), active]));
    }

    private static string Header(WatchPage page, int limit)
    {
        var total = page.Changes.Count.ToString(CultureInfo.InvariantCulture);
        var count = page.Changes.Count > limit
            ? "the newest " + limit.ToString(CultureInfo.InvariantCulture) + " of " + total + " changes - max=" + total + " lists all"
            : total + " changes";

        return count + (page.Dropped ? " (older ones were dropped: the buffer keeps " + WatchLog.Capacity.ToString(CultureInfo.InvariantCulture) + ")" : string.Empty);
    }
}
