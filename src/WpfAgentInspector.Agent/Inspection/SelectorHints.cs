using System.Text.RegularExpressions;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static partial class SelectorHints
{
    private const int NodeBudget = 20000;
    private const int Shown = 5;
    private const int MinimumToken = 3;
    private const int LabelLimit = 60;

    private const string WordBreakPattern = "(?<=[a-z0-9])(?=[A-Z])|[^A-Za-z0-9]+";

#if NET
    [GeneratedRegex(WordBreakPattern, RegexOptions.CultureInvariant)]
    private static partial Regex WordBreak();
#else
    private static readonly Regex WordBreakRegex = new(WordBreakPattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static Regex WordBreak() => WordBreakRegex;
#endif

    public static Task<IReadOnlyList<string>> NearestAsync(string selector, CancellationToken cancellationToken) =>
        RankedAsync(Tokens(Needle(selector)), LabelOf, cancellationToken);

    public static Task<IReadOnlyList<string>> NearestTypeAsync(string type, CancellationToken cancellationToken)
    {
        var name = Needle(type);

        return RankedAsync(Tokens(name.Substring(name.LastIndexOf('.') + 1)), static node => node.GetType().Name, cancellationToken);
    }

    private static async Task<IReadOnlyList<string>> RankedAsync(List<string> tokens, Func<object, string> label, CancellationToken cancellationToken)
    {
        if (tokens.Count is 0)
            return [];

        var labels = new List<string>();

        foreach (var root in (await UiRoots.ScanAsync(includeHidden: true, cancellationToken).ConfigureAwait(false)).Roots)
            labels.AddRange(await Ui.RunAsync(root.Dispatcher, () => Score(root.Visual, tokens, label), cancellationToken).ConfigureAwait(false));

        return [.. labels.Distinct(StringComparer.Ordinal).Take(Shown)];
    }

    private static string Needle(string selector)
    {
        var text = selector.Trim().Trim('"', '\'');
        var bracket = text.IndexOf('[');
        var marker = text.IndexOfAny(['#', '@']);

        text = bracket > 0 ? text.Substring(0, bracket) : text;

        return marker >= 0 && marker < text.Length - 1 ? text.Substring(marker + 1) : text;
    }

    private static List<string> Tokens(string text) =>
        [.. WordBreak().Split(text).Where(static word => word.Length >= MinimumToken).Select(static word => word.ToUpperInvariant()).Distinct(StringComparer.Ordinal)];

    private static List<string> Score(object root, List<string> tokens, Func<object, string> label)
    {
        var hints = new List<Hint>();
        var pending = new Stack<object>();
        var needed = Math.Max(1, (tokens.Count + 1) / 2);

        pending.Push(root);

        for (var visited = 0; pending.Count > 0 && visited < NodeBudget; visited++)
        {
            var node = pending.Pop();

            if (Matched(label(node), tokens) is var score && score >= needed)
                hints.Add(new Hint(score, node));

            ElementSelector.PushChildren(pending, node);
        }

        return [.. hints.OrderByDescending(static hint => hint.Score).Take(Shown).Select(static hint => Describe.Node(hint.Node))];
    }

    private static string LabelOf(object node) =>
        Describe.NameOf(node) + " " + Describe.AutomationIdOf(node) + " " + Texts.Clip(Texts.Of(node) ?? string.Empty, LabelLimit);

    private static int Matched(string label, List<string> tokens)
    {
        var upper = label.ToUpperInvariant();

        return tokens.Count(token => TextScan.ContainsOrdinal(upper, token));
    }

    private sealed record Hint(int Score, object Node);
}
