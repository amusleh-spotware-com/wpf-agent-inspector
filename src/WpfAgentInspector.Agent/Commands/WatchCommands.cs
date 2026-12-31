using WpfAgentInspector.Agent.Diagnostics;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class WatchCommands
{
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
        var started = await Ui.OnAsync(target, () => WatchStart.Begin(target, path), cancellationToken).ConfigureAwait(false);

        return CommandResult.Of("watching " + started.Watching + " - act, then watch_property action=read" + (since > 0 ? " since=" + since.ToString(CultureInfo.InvariantCulture) : string.Empty) + started.Notes);
    }

    private static CommandResult Stopped(int count) =>
        CommandResult.Of("stopped " + count.ToString(CultureInfo.InvariantCulture) + " watches - recorded changes stay readable");

    private static CommandResult Read(CommandArguments arguments, string? element)
    {
        var path = arguments.Text("name");
        var limit = arguments.Integer("max", 100, 1, WatchLog.Capacity);
        var page = WatchLog.Since(arguments.Integer("since", 0, 0, int.MaxValue), element, path);
        var shown = page.Changes.Skip(page.Changes.Count - limit).ToList();
        var watches = PropertyWatches.Matching(element, path);
        var active = watches.Count is 0 ? "nothing is watched now - action=start" : "watching now: " + string.Join("; ", watches.Select(static watch => watch.Render()));

        return CommandResult.Of(string.Join("\n", [Header(page, limit), .. shown.Select(static record => record.Text), .. SkipNote(shown), active]));
    }

    private static string[] SkipNote(List<WatchRecord> shown) => shown.Count(static record => record.CallerSkipped) switch
    {
        0 => [],
        var skipped => [Texts.Invariant($"note: caller=skipped on {skipped} of these changes: in one second a watch reads the caller of the first {CallerBudget.PerSecond} notifications it gets, then of every {CallerBudget.Every}th")],
    };

    private static string Header(WatchPage page, int limit)
    {
        var total = page.Changes.Count.ToString(CultureInfo.InvariantCulture);
        var count = page.Changes.Count > limit
            ? "the newest " + limit.ToString(CultureInfo.InvariantCulture) + " of " + total + " changes - max=" + total + " lists all"
            : total + " changes";

        return count + (page.Dropped ? " (older ones were dropped: the buffer keeps " + WatchLog.Capacity.ToString(CultureInfo.InvariantCulture) + ")" : string.Empty);
    }
}
