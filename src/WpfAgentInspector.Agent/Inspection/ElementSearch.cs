using System.Windows;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class ElementSearch(ElementFilter filter, FindQuery query, int limit)
{
    private readonly List<string> lines = [];
    private readonly HashSet<int> named = [];
    private int position;

    public FindQuery Query => query;

    public int Count { get; private set; }

    public int Visited { get; private set; }

    public int Described { get; private set; }

    public int Tested { get; private set; }

    public int Readable { get; private set; }

    public int Blocked { get; private set; }

    public bool Walk(object scope)
    {
        var pending = new Stack<object>();

        pending.Push(scope);

        while (pending.Count > 0)
        {
            var node = pending.Pop();

            Visited++;

            if (Found(node) && query.Selector is { Text: not null })
                continue;

            foreach (var child in TreeChildren.Of(node, filter.Kind).Reverse())
                pending.Push(child);
        }

        return true;
    }

    public string Render()
    {
        var shown = lines.Count.ToString(CultureInfo.InvariantCulture);
        var summary = Count > lines.Count
            ? shown + "/" + Count.ToString(CultureInfo.InvariantCulture) + " elements" + query.Note + " truncated - narrow with type=, name=, text= or root="
            : shown + " elements" + query.Note;

        return summary + "\n" + string.Join("\n", lines);
    }

    private bool Found(object node)
    {
        if (!filter.Describes(node) || !query.Matches(node) || (query.Selector?.Index is { } index && position++ != index))
            return false;

        Described++;

        if ((filter.VisibleOnly && node is not UIElement { IsVisible: true }) || !PropertyOk(node))
            return false;

        if (++Count <= limit)
            lines.Add(Row(node));

        return true;
    }

    private bool PropertyOk(object node)
    {
        var match = filter.Compare(node);

        Tested++;
        Blocked += match is PropertyMatch.Blocked ? 1 : 0;
        Readable += match is PropertyMatch.Same or PropertyMatch.Different ? 1 : 0;

        return match is PropertyMatch.Same;
    }

    private string Row(object node)
    {
        named.Add(Handles.IdOf(node));

        return Describe.Node(node) + (node is DependencyObject dependency && Owner(dependency) is { } parent ? "  < " + ParentText(parent) : string.Empty);
    }

    private string ParentText(object parent) =>
        named.Add(Handles.IdOf(parent)) ? Describe.Short(parent) : Handles.Label(parent);

    private static DependencyObject? Owner(DependencyObject node)
    {
        var current = TreeChildren.Parent(node);

        while (current is not null && Describe.IsTemplatePart(current))
            current = TreeChildren.Parent(current);

        return current;
    }
}
