using System.Windows;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record SearchHits(List<string> Lines, int Count);

internal sealed record ElementFilter(string? Type, bool ExactType, string? Name, string? AutomationId, string? Text, string? Property, string? Value, bool VisibleOnly, TreeKind Kind, string? Query)
{
    public static ElementFilter From(CommandArguments arguments)
    {
        var filter = new ElementFilter(
            arguments.Text("type"),
            arguments.Flag("exact"),
            arguments.Text("name"),
            arguments.Text("automationId"),
            arguments.Text("text"),
            arguments.Text("property"),
            arguments.Text("value"),
            arguments.Flag("visibleOnly"),
            TreeChildren.Parse(arguments.Text("tree")),
            arguments.Text("query"));

        return filter is { Type: null, Name: null, AutomationId: null, Text: null, Property: null, Query: null }
            ? throw AgentErrors.Failed("find_elements needs at least one of query=, type=, name=, automationId=, text= or property=", "pass query= to match any of name, automation id, text or type, or call get_tree to see everything")
            : filter;
    }

    public SearchHits Search(object scope, int limit)
    {
        var lines = new List<string>();
        var count = 0;
        var pending = new Stack<object>();

        pending.Push(scope);

        while (pending.Count > 0)
        {
            var node = pending.Pop();

            if (Matches(node) && ++count <= limit)
                lines.Add(Describe.Node(node) + ParentText(node));

            foreach (var child in TreeChildren.Of(node, Kind).Reverse())
                pending.Push(child);
        }

        return new SearchHits(lines, count);
    }

    public bool Matches(object node) =>
        TypeOk(node.GetType())
        && Like(Describe.NameOf(node), Name)
        && Like(Describe.AutomationIdOf(node), AutomationId)
        && Contains(Texts.Of(node), Text)
        && (!VisibleOnly || node is UIElement { IsVisible: true })
        && QueryOk(node)
        && PropertyOk(node);

    private bool QueryOk(object node) =>
        Query is null || new[] { Describe.NameOf(node), Describe.AutomationIdOf(node), Texts.Of(node), node.GetType().Name }.Any(label => Contains(label, Query));

    private bool TypeOk(Type type)
    {
        if (Type is null)
            return true;

        for (var current = type; current is not null; current = ExactType ? null : current.BaseType)
        {
            if (ElementQuery.TypeMatches(current, Type))
                return true;
        }

        return false;
    }

    private bool PropertyOk(object node)
    {
        if (Property is null)
            return true;

        try
        {
            var value = MemberPath.Read(node, Property).Value;

            return Value is null || Values.Same(value, Value);
        }
        catch (AgentException)
        {
            return false;
        }
    }

    private static bool Like(string? actual, string? pattern) => pattern switch
    {
        null => true,
        _ when actual is null => false,
        _ when pattern.Length > 1 && pattern[0] == '*' && pattern[pattern.Length - 1] == '*' => TextScan.ContainsIgnoreCase(actual, pattern.Substring(1, pattern.Length - 2)),
        _ when pattern[0] == '*' => actual.EndsWith(pattern.Substring(1), StringComparison.OrdinalIgnoreCase),
        _ when pattern[pattern.Length - 1] == '*' => actual.StartsWith(pattern.Substring(0, pattern.Length - 1), StringComparison.OrdinalIgnoreCase),
        _ => string.Equals(actual, pattern, StringComparison.Ordinal),
    };

    private static bool Contains(string? actual, string? fragment) =>
        fragment is null || actual is not null && TextScan.ContainsIgnoreCase(actual, fragment);

    private static string ParentText(object node) =>
        node is DependencyObject dependency && Owner(dependency) is { } parent ? "  < " + Describe.Short(parent) : string.Empty;

    private static DependencyObject? Owner(DependencyObject node)
    {
        var current = TreeChildren.Parent(node);

        while (current is not null && Describe.IsTemplatePart(current))
            current = TreeChildren.Parent(current);

        return current;
    }
}
