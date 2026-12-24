namespace WpfAgentInspector.Agent.Inspection;

internal sealed record FindQuery(ElementQuery? Selector, IReadOnlyList<string> Fragments, string Note)
{
    private const int MinimumWord = 3;

    private static readonly FindQuery Anything = new(null, [], string.Empty);

    public static IReadOnlyList<FindQuery> Readings(string? text)
    {
        if (text is null)
            return [Anything];

        var readings = new List<FindQuery>();
        var selector = SelectorOf(text);

        if (selector is not null)
            readings.Add(new FindQuery(selector, [], string.Empty));

        readings.Add(new FindQuery(null, [text], string.Empty));

        if (selector?.Text is null && Words(text) is { Count: > 0 } words)
            readings.Add(new FindQuery(null, words, " (matched any of: " + string.Join(", ", words) + ")"));

        return readings;
    }

    public bool Matches(object node) =>
        Selector is { } selector ? Selects(selector, node) : Fragments.Count is 0 || Labels(node).Any(IsNamedByAFragment);

    private static ElementQuery? SelectorOf(string text)
    {
        var parsed = ElementQuery.Parse(text);

        return parsed is { Name: not null } or { AutomationId: not null } or { Text: not null } or { Type: not null, Index: not null } ? parsed : null;
    }

    private static List<string> Words(string text)
    {
        var parts = text.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        return parts.Length < 2
            ? []
            : [.. parts.Select(static part => part.Trim('"', '\'', '#', '@')).Where(static word => word.Length >= MinimumWord).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    private static bool Selects(ElementQuery selector, object node) =>
        (selector.Type is null || ElementQuery.TypeMatches(node.GetType(), selector.Type))
        && ElementFilter.Like(Describe.NameOf(node), selector.Name)
        && ElementFilter.Like(Describe.AutomationIdOf(node), selector.AutomationId)
        && (selector.Text is null || Texts.Of(node) == selector.Text);

    private static string?[] Labels(object node) =>
        [Describe.NameOf(node), Describe.AutomationIdOf(node), Texts.Of(node), node.GetType().Name];

    private bool IsNamedByAFragment(string? label) => Fragments.Any(fragment => ElementFilter.Contains(label, fragment));
}
