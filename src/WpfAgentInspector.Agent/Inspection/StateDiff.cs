namespace WpfAgentInspector.Agent.Inspection;

internal sealed record TextChange(ElementState Before, ElementState After);

internal sealed class StateDiff
{
    public List<ElementState> Removed { get; } = [];

    public List<ElementState> Added { get; } = [];

    public List<TextChange> Texts { get; } = [];

    public bool Cut { get; private set; }

    public bool Nothing => Removed.Count is 0 && Added.Count is 0;

    public bool OnlyFocus { get; private set; } = true;

    public static StateDiff Between(UiCapture before, UiCapture after, bool full)
    {
        var diff = new StateDiff();

        foreach (var root in after.Roots)
        {
            if (before.Find(root.Visual) is not { } earlier)
                continue;

            var cut = earlier.Cut || root.Cut;

            diff.Cut |= cut;

            if (full || !cut)
                diff.Compare(earlier.Nodes, root.Nodes, full);
        }

        return diff;
    }

    private void Compare(List<ElementState> earlier, List<ElementState> later, bool focus)
    {
        var places = Places(earlier);
        var kept = new bool[earlier.Count];
        var known = 0;

        foreach (var state in later)
        {
            if (!places.TryGetValue(state.Element, out var place))
            {
                Added.Add(state);
                continue;
            }

            known++;
            kept[place] = Same(earlier[place], state, focus);
        }

        for (var index = 0; index < kept.Length; index++)
        {
            if (!kept[index])
                Removed.Add(earlier[index]);
        }

        OnlyFocus &= known == earlier.Count && known == later.Count;
    }

    private bool Same(ElementState before, ElementState after, bool focus)
    {
        if (before.Matches(after, focus))
            return true;

        Added.Add(after);
        OnlyFocus &= before.Matches(after, focus: false);

        if (before.Text != after.Text)
            Texts.Add(new TextChange(before, after));

        return false;
    }

    private static Dictionary<object, int> Places(List<ElementState> states)
    {
        var places = new Dictionary<object, int>(states.Count);

        for (var index = 0; index < states.Count; index++)
            places[states[index].Element] = index;

        return places;
    }
}
