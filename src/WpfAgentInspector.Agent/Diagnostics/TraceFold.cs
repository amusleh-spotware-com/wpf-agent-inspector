using System.Text.RegularExpressions;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed record TracedLine(string Text, int Count, long Newest)
{
    public string Render() => "trace: " + Text + (Count > 1 ? "  x" + Count.ToString(CultureInfo.InvariantCulture) : string.Empty);
}

internal static partial class TraceFold
{
    private const string VariablePattern = """
        '[^']*'|"[^"]*"|[0-9]+
        """;

#if NET
    [GeneratedRegex(VariablePattern, RegexOptions.CultureInvariant)]
    private static partial Regex Variable();
#else
    private static readonly Regex VariableRegex = new(VariablePattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static Regex Variable() => VariableRegex;
#endif

    public static List<TracedLine> Distinct(IEnumerable<TraceEntry> entries) =>
        [.. entries.GroupBy(static entry => entry.Text, StringComparer.Ordinal).Select(static same => new TracedLine(same.Key, same.Count(), same.Max(static entry => entry.Sequence)))];

    public static List<TracedLine> Fold(IEnumerable<TracedLine> lines) =>
        [.. lines.GroupBy(static line => Shape(line.Text), StringComparer.Ordinal).Select(Example).OrderByDescending(static line => line.Count)];

    public static string Shape(string text) => Variable().Replace(text, "*");

    private static TracedLine Example(IGrouping<string, TracedLine> alike)
    {
        var newest = alike.OrderByDescending(static line => line.Newest).First();

        return newest with { Count = alike.Sum(static line => line.Count) };
    }
}
