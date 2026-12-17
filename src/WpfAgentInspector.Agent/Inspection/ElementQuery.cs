using System.Windows;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record ElementQuery(string? Type, string? Name, string? AutomationId, string? Text, int? Index)
{
    public static ElementQuery Parse(string selector)
    {
        var text = selector.Trim();

        if (text.Length >= 2 && text[0] is '"' or '\'' && text[text.Length - 1] == text[0])
            return new ElementQuery(null, null, null, text.Substring(1, text.Length - 2), null);

        var (core, index) = SplitIndex(text);
        var hash = core.IndexOf('#');
        var at = core.IndexOf('@');
        var cut = hash >= 0 ? hash : at;
        var type = cut < 0 ? core : core.Substring(0, cut);

        return new ElementQuery(Blank(type), hash >= 0 ? Blank(core.Substring(hash + 1)) : null, at >= 0 ? Blank(core.Substring(at + 1)) : null, null, index);
    }

    public bool Matches(object node) =>
        (Type is null || TypeMatches(node.GetType(), Type))
        && (Name is null || Describe.NameOf(node) == Name)
        && (AutomationId is null || Describe.AutomationIdOf(node) == AutomationId)
        && (Text is null || Texts.Of(node) == Text);

    public static bool TypeMatches(Type type, string name) =>
        string.Equals(type.Name, name, StringComparison.Ordinal) || string.Equals(type.FullName, name, StringComparison.Ordinal);

    private static IndexedText SplitIndex(string text)
    {
        if (text.Length < 3 || text[text.Length - 1] != ']')
            return new IndexedText(text, null);

        var open = text.LastIndexOf('[');

        return open > 0 && TextScan.TryParseInteger(text, open + 1, text.Length - open - 2, out var index)
            ? new IndexedText(text.Substring(0, open), index)
            : new IndexedText(text, null);
    }

    private readonly record struct IndexedText(string Core, int? Index);

    private static string? Blank(string text) => text.Length is 0 ? null : text;
}

internal static class ElementSelector
{
    private const int CandidateLimit = 6;

    public static async Task<object> ResolveAsync(string selector, CancellationToken cancellationToken)
    {
        if (await TryResolveAsync(selector, cancellationToken).ConfigureAwait(false) is { } found)
            return found;

        throw AgentErrors.ElementNotFound(selector, await SelectorHints.NearestAsync(selector, cancellationToken).ConfigureAwait(false));
    }

    public static async Task<object?> TryResolveAsync(string selector, CancellationToken cancellationToken)
    {
        if (string.Equals(selector, "app", StringComparison.OrdinalIgnoreCase))
            return Application.Current ?? throw AgentErrors.ElementNotFound(selector);

        if (Handles.TryParse(selector, out var id))
            return Handles.Find(id) ?? throw AgentErrors.ElementGone(selector);

        var query = ElementQuery.Parse(selector);
        var matches = await SearchAsync(query, query.Index is { } index ? index + 1 : CandidateLimit, cancellationToken).ConfigureAwait(false);

        return Pick(selector, query, matches);
    }

    public static async Task<object> ResolveOrMainAsync(string? selector, CancellationToken cancellationToken) =>
        selector is { Length: > 0 } ? await ResolveAsync(selector, cancellationToken).ConfigureAwait(false) : (await UiRoots.MainAsync(cancellationToken).ConfigureAwait(false)).Visual;

    private static object? Pick(string selector, ElementQuery query, List<Match> matches)
    {
        if (query.Index is { } index)
            return index < matches.Count ? matches[index].Node : null;

        return matches.Count switch
        {
            0 => null,
            1 => matches[0].Node,
            _ => throw AgentErrors.Ambiguous(selector, matches.Select(static match => match.Description), matches.Count),
        };
    }

    private static async Task<List<Match>> SearchAsync(ElementQuery query, int limit, CancellationToken cancellationToken)
    {
        var matches = new List<Match>();

        foreach (var root in await UiRoots.AllAsync(includeHidden: true, cancellationToken).ConfigureAwait(false))
        {
            if (matches.Count >= limit)
                break;

            matches.AddRange(await Ui.RunAsync(root.Dispatcher, () => Walk(root.Visual, query, limit - matches.Count), cancellationToken).ConfigureAwait(false));
        }

        return matches;
    }

    private static List<Match> Walk(object root, ElementQuery query, int limit)
    {
        var found = new List<Match>();
        var pending = new Stack<object>();

        pending.Push(root);

        while (pending.Count > 0 && found.Count < limit)
        {
            var node = pending.Pop();

            if (query.Matches(node))
            {
                found.Add(new Match(node, Describe.Node(node)));

                if (query.Text is not null)
                    continue;
            }

            PushChildren(pending, node);
        }

        return found;
    }

    public static void PushChildren(Stack<object> pending, object node)
    {
        var children = TreeChildren.VisualChildren(node).ToArray();

        for (var index = children.Length - 1; index >= 0; index--)
            pending.Push(children[index]);
    }

    private sealed record Match(object Node, string Description);
}
