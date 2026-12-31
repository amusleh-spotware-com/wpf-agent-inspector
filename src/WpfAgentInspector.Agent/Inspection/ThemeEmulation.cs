using System.Windows;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class ThemeEmulation
{
    private static readonly List<Swap> Swaps = [];

    public static bool IsActive => Swaps.Count > 0;

    public static IReadOnlyList<string> Lines() =>
        [.. Swaps.Select(static swap => "theme " + SourceOf(swap.Replacement) + " in place of " + SourceOf(swap.Original))];

    public static bool Apply(ResourceDictionary root, string theme, string? replace)
    {
        var loaded = Load(theme);
        var slot = Find(root, replace);
        var shown = slot.Owner.MergedDictionaries[slot.Index];
        var earlier = SwapOf(shown);

        slot.Owner.MergedDictionaries[slot.Index] = loaded;

        if (earlier is not null)
            Swaps.Remove(earlier);

        Swaps.Add(new Swap(slot.Owner, earlier?.Original ?? shown, loaded));

        return true;
    }

    public static bool Restore()
    {
        foreach (var swap in Swaps)
        {
            var index = swap.Owner.MergedDictionaries.IndexOf(swap.Replacement);

            if (index >= 0)
                swap.Owner.MergedDictionaries[index] = swap.Original;
        }

        Swaps.Clear();

        return true;
    }

    private static ResourceDictionary Load(string theme)
    {
        try
        {
            return new ResourceDictionary { Source = new Uri(theme, UriKind.RelativeOrAbsolute) };
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw AgentErrors.Failed("the theme '" + theme + "' did not load, nothing changed: " + exception.Message + (exception.InnerException is { } inner ? " - " + inner.Message : string.Empty), "pass theme= as Themes/Dark.xaml for the app's own assembly or /Assembly;component/Themes/Dark.xaml for a library");
        }
    }

    private static Slot Find(ResourceDictionary root, string? replace)
    {
        var slots = Slots(root).ToList();
        var matches = replace is null ? slots : [.. slots.Where(slot => TextScan.ContainsIgnoreCase(slot.Source, replace))];

        return matches.Count is 1 ? matches[0] : throw NotOne(slots, matches.Count);
    }

    private static AgentException NotOne(List<Slot> slots, int matches) => slots.Count is 0
        ? AgentErrors.Failed("the application resources merge no dictionary to replace", "call set_resource key=<brush> value=<colour> to change single resources live")
        : AgentErrors.Failed(matches.ToString(CultureInfo.InvariantCulture) + " merged dictionaries match, one must:\n" + string.Join("\n", slots.Take(20).Select(static slot => "  " + slot.Source)), "pass replace=<a part of one Source above that no other has>");

    private static IEnumerable<Slot> Slots(ResourceDictionary owner)
    {
        for (var index = 0; index < owner.MergedDictionaries.Count; index++)
        {
            var merged = owner.MergedDictionaries[index];

            yield return new Slot(owner, index, SourceOf(SwapOf(merged)?.Original ?? merged));

            foreach (var nested in Slots(merged))
                yield return nested;
        }
    }

    private static Swap? SwapOf(ResourceDictionary dictionary) => Swaps.Find(swap => ReferenceEquals(swap.Replacement, dictionary));

    private static string SourceOf(ResourceDictionary dictionary) => dictionary.Source?.OriginalString ?? "(inline)";

    private sealed record Swap(ResourceDictionary Owner, ResourceDictionary Original, ResourceDictionary Replacement);

    private sealed record Slot(ResourceDictionary Owner, int Index, string Source);
}
