using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal enum PropertyMatch
{
    Missing,
    Blocked,
    Different,
    Same,
}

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

    public bool Describes(object node) =>
        TypeOk(node.GetType())
        && Like(Describe.NameOf(node), Name)
        && Like(Describe.AutomationIdOf(node), AutomationId)
        && Contains(Texts.Of(node), Text);

    public PropertyMatch Compare(object node)
    {
        if (Property is null)
            return PropertyMatch.Same;

        try
        {
            var value = MemberPath.Read(node, Property).Value;

            return Value is null || Values.Same(value, Value) ? PropertyMatch.Same : PropertyMatch.Different;
        }
        catch (AgentException exception)
        {
            return exception.Code is "PropertyNotFound" ? PropertyMatch.Missing : PropertyMatch.Blocked;
        }
    }

    public static bool Like(string? actual, string? pattern) => pattern switch
    {
        null => true,
        _ when actual is null => false,
        _ when pattern.Length > 1 && pattern[0] == '*' && pattern[pattern.Length - 1] == '*' => TextScan.ContainsIgnoreCase(actual, pattern.Substring(1, pattern.Length - 2)),
        _ when pattern[0] == '*' => actual.EndsWith(pattern.Substring(1), StringComparison.OrdinalIgnoreCase),
        _ when pattern[pattern.Length - 1] == '*' => actual.StartsWith(pattern.Substring(0, pattern.Length - 1), StringComparison.OrdinalIgnoreCase),
        _ => string.Equals(actual, pattern, StringComparison.Ordinal),
    };

    public static bool Contains(string? actual, string? fragment) =>
        fragment is null || actual is not null && TextScan.ContainsIgnoreCase(actual, fragment);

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
}
