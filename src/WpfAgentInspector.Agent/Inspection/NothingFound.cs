namespace WpfAgentInspector.Agent.Inspection;

internal static class NothingFound
{
    public static async Task<string> ExplainAsync(ElementFilter filter, SearchScope scope, ElementSearch search, CancellationToken cancellationToken)
    {
        var hidden = await HiddenAsync(filter, scope, search, cancellationToken).ConfigureAwait(false);
        var lines = new List<string> { "0 elements", "searched " + scope.Label + ", " + SearchScope.Counted(search.Visited, "element") + hidden };

        if (PropertyLine(filter.Property, search) is { } property)
            lines.Add(property);

        if (search.Described is 0 && await ClosestAsync(filter, cancellationToken).ConfigureAwait(false) is { Count: > 0 } closest)
            lines.AddRange([scope.WholeApp ? "closest:" : "closest in the whole app:", .. closest]);

        return string.Join("\n", lines);
    }

    private static async Task<string> HiddenAsync(ElementFilter filter, SearchScope scope, ElementSearch search, CancellationToken cancellationToken)
    {
        if (search.Described == search.Tested)
            return string.Empty;

        var all = await scope.RunAsync(new ElementSearch(filter with { VisibleOnly = false }, search.Query, 0), cancellationToken).ConfigureAwait(false);

        return all.Count switch
        {
            0 => string.Empty,
            1 => "; 1 more matches but is not visible",
            var count => "; " + count.ToString(CultureInfo.InvariantCulture) + " more match but are not visible",
        };
    }

    private static string? PropertyLine(string? path, ElementSearch search)
    {
        if (path is null || search.Tested is 0 || search.Readable > 0)
            return null;

        var subject = search.Tested == search.Visited ? "no element has" : "the other conditions match " + SearchScope.Counted(search.Tested, "element") + "; none has";
        var blocked = search.Blocked is 0 ? string.Empty : "; on " + search.Blocked.ToString(CultureInfo.InvariantCulture) + " of them it stops at a null value or a missing item";

        return subject + " a property path '" + path + "'" + blocked;
    }

    private static async Task<IReadOnlyList<string>> ClosestAsync(ElementFilter filter, CancellationToken cancellationToken)
    {
        var closest = (filter.Query ?? filter.Name ?? filter.AutomationId ?? filter.Text) is { Length: > 0 } label
            ? await SelectorHints.NearestAsync(label, cancellationToken).ConfigureAwait(false)
            : [];

        return closest.Count is 0 && (filter.Query ?? filter.Type) is { Length: > 0 } type
            ? await SelectorHints.NearestTypeAsync(type, cancellationToken).ConfigureAwait(false)
            : closest;
    }
}
