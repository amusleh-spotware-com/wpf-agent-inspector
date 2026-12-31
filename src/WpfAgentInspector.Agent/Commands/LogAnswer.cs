using WpfAgentInspector.Agent.Diagnostics;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class LogAnswer
{
    public static string Render(CommandArguments arguments, IEnumerable<LogLine> source, string noun)
    {
        var filter = arguments.Text("filter");
        var since = arguments.Integer("since", 0, 0, int.MaxValue);
        var limit = arguments.Integer("max", 200, 1, 2000);
        var matching = source.Where(line => line.Sequence > since && (filter is null || TextScan.ContainsIgnoreCase(line.Text, filter)));
        LogLine[] entries = since > 0 ? [.. matching.OrderBy(static line => line.Sequence)] : [.. matching];
        var lines = arguments.Flag("unique") ? Unique(entries) : [.. entries.Select(line => Render(line) + Repeated(line, since))];
        var shown = lines.Skip(Math.Max(0, lines.Count - limit)).ToList();

        return Header(shown.Count, lines.Count, noun) + (shown.Count is 0 ? string.Empty : "\n" + string.Join("\n", shown));
    }

    private static string Header(int shown, int total, string noun) => shown < total
        ? Texts.Invariant($"{shown}/{total} {noun} truncated to the newest - narrow with filter= or since=")
        : Texts.Invariant($"{total} {noun}");

    private static string Render(LogLine line) =>
        Texts.Invariant($"#{line.Sequence} +{(line.Utc - TraceLog.StartedUtc).TotalSeconds:0.0}s {line.Detail}");

    private static string Repeated(LogLine line, int since) =>
        line.StartedAs is { } started && started <= since ? Texts.Invariant($" (started as #{started})") : string.Empty;

    private static List<string> Unique(LogLine[] entries) =>
        [.. entries.GroupBy(static line => line.Text, StringComparer.Ordinal)
            .Select(static group => group.Key + (group.Count() > 1 ? "  x" + group.Count().ToString(CultureInfo.InvariantCulture) : string.Empty))];
}
