using WpfAgentInspector.Agent.Diagnostics;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class LogCommands
{
    public static void Register(CommandRouter router) => router.Add("trace_log", ReadAsync);

    private static Task<CommandResult> ReadAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        if (arguments.Flag("clear"))
        {
            TraceLog.Clear();

            return CommandResult.Done("trace log cleared");
        }

        var filter = arguments.Text("filter");
        var since = arguments.Integer("since", 0, 0, int.MaxValue);
        var limit = arguments.Integer("max", 200, 1, 2000);
        var entries = TraceLog.Snapshot().Where(entry => entry.Sequence > since && (filter is null || TextScan.ContainsIgnoreCase(entry.Text, filter))).ToArray();
        var lines = arguments.Flag("unique") ? Unique(entries) : [.. entries.Select(Render)];
        var shown = lines.Skip(Math.Max(0, lines.Count - limit)).ToList();
        var header = shown.Count < lines.Count
            ? shown.Count.ToString(CultureInfo.InvariantCulture) + "/" + lines.Count.ToString(CultureInfo.InvariantCulture) + " trace lines truncated to the newest - narrow with filter= or since="
            : lines.Count.ToString(CultureInfo.InvariantCulture) + " trace lines";

        return CommandResult.Done(header + (shown.Count is 0 ? string.Empty : "\n" + string.Join("\n", shown)));
    }

    private static string Render(TraceEntry entry) =>
        Texts.Invariant($"#{entry.Sequence} +{(entry.Utc - TraceLog.StartedUtc).TotalSeconds:0.0}s {entry.Text}");

    private static List<string> Unique(TraceEntry[] entries) =>
        [.. entries.GroupBy(static entry => entry.Text, StringComparer.Ordinal)
            .Select(static group => group.Key + (group.Count() > 1 ? "  x" + group.Count().ToString(CultureInfo.InvariantCulture) : string.Empty))];
}
