using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record SearchScope(IReadOnlyList<object> Nodes, string Label, bool WholeApp)
{
    public static async Task<SearchScope> OfAsync(string? root, CancellationToken cancellationToken)
    {
        if (root is not { Length: > 0 })
            return Of(await UiRoots.AllAsync(includeHidden: true, cancellationToken).ConfigureAwait(false));

        var node = await ElementSelector.ResolveAsync(root, cancellationToken).ConfigureAwait(false);
        var name = await Ui.OnAsync(node, () => Describe.Short(node), cancellationToken).ConfigureAwait(false);

        return new SearchScope([node], "under " + name, false);
    }

    public async Task<ElementSearch> RunAsync(ElementSearch search, CancellationToken cancellationToken)
    {
        foreach (var node in Nodes)
            await Ui.OnAsync(node, () => search.Walk(node), cancellationToken).ConfigureAwait(false);

        return search;
    }

    public static string Counted(int count, string noun) =>
        count.ToString(CultureInfo.InvariantCulture) + " " + noun + (count is 1 ? string.Empty : "s");

    private static SearchScope Of(IReadOnlyList<UiRoot> roots)
    {
        var popups = roots.Count(static root => root.IsPopup);
        var label = Counted(roots.Count - popups, "window") + (popups is 0 ? string.Empty : " and " + Counted(popups, "popup"));

        return new SearchScope([.. roots.Select(static root => root.Visual)], label, true);
    }
}
