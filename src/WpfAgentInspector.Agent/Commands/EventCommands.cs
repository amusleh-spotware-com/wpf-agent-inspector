using WpfAgentInspector.Agent.Diagnostics;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class EventCommands
{
    public static void Register(CommandRouter router) => router.Add("trace_events", TraceAsync);

    private static async Task<CommandResult> TraceAsync(CommandArguments arguments, CancellationToken cancellationToken) =>
        (arguments.Text("action") ?? "read").ToUpperInvariant() switch
        {
            "START" => await StartAsync(arguments, cancellationToken).ConfigureAwait(false),
            "STOP" => Stop(),
            "CLEAR" => Cleared(),
            "READ" => Read(arguments),
            var other => throw AgentErrors.Invalid("action", other, "start, stop, read or clear"),
        };

    private static async Task<CommandResult> StartAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var names = (arguments.Text("events") ?? string.Empty).Split([',', ' ', CommandArguments.ListSeparator], StringSplitOptions.RemoveEmptyEntries);
        var scope = arguments.Text("element") is { Length: > 0 } selector ? await ElementSelector.ResolveAsync(selector, cancellationToken).ConfigureAwait(false) : null;

        EventTrace.Start(names, scope, clear: !arguments.Text("clear")?.Equals("false", StringComparison.OrdinalIgnoreCase) ?? true);

        var what = names.Length is 0 ? "every routed event except the noisy mouse-move family" : string.Join(", ", names);
        var where = scope is null ? "anywhere in the app" : "under " + await Ui.OnAsync(scope, () => Describe.Short(scope), cancellationToken).ConfigureAwait(false);

        return CommandResult.Of("tracing " + what + " " + where + " - read with trace_events action=read");
    }

    private static CommandResult Stop()
    {
        EventTrace.Disable();

        return CommandResult.Of("tracing stopped - recorded events stay readable");
    }

    private static CommandResult Cleared()
    {
        EventTrace.Clear();

        return CommandResult.Of("event trace cleared");
    }

    private static CommandResult Read(CommandArguments arguments)
    {
        var since = arguments.Integer("since", 0, 0, int.MaxValue);
        var limit = arguments.Integer("max", 200, 1, 1000);
        var records = EventTrace.Since(since);
        var shown = records.Skip(Math.Max(0, records.Length - limit)).ToArray();
        var header = (records.Length > shown.Length
            ? shown.Length.ToString(CultureInfo.InvariantCulture) + "/" + records.Length.ToString(CultureInfo.InvariantCulture) + " events truncated to the newest - pass since=" + shown[0].Sequence.ToString(CultureInfo.InvariantCulture)
            : records.Length.ToString(CultureInfo.InvariantCulture) + " events") + (EventTrace.Enabled ? string.Empty : " (tracing is off - action=start)");

        return CommandResult.Of(header + (shown.Length is 0 ? string.Empty : "\n" + string.Join("\n", shown.Select(static record => record.Render()))));
    }
}
