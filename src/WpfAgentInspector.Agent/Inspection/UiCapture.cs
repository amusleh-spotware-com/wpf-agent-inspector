namespace WpfAgentInspector.Agent.Inspection;

internal sealed record RootCapture(object Visual, List<ElementState> Nodes, bool Cut);

internal sealed record UiCapture(IReadOnlyList<RootCapture> Roots, int Skipped)
{
    public IReadOnlyList<object> Hidden { get; init; } = [];

    public RootCapture? Find(object visual) => Roots.FirstOrDefault(root => ReferenceEquals(root.Visual, visual));

    public KnownRoots Known() =>
        new([.. Roots.Select(static root => new KnownRoot(new WeakReference(root.Visual), root.Nodes[0].Line()))], Skipped) { Hidden = [.. Hidden.Select(static visual => new WeakReference(visual))] };
}

internal sealed record KnownRoot(WeakReference Visual, string Line);

internal sealed record KnownRoots(IReadOnlyList<KnownRoot> Roots, int Skipped)
{
    public IReadOnlyList<WeakReference> Hidden { get; init; } = [];

    public List<string> ChangesTo(KnownRoots after)
    {
        var opened = Skipped > 0 ? [] : after.Roots.Where(root => !Has(root));
        var closed = after.Skipped > 0 ? [] : Roots.Where(root => !after.Has(root));

        return [.. opened.Select(root => (Hides(root) ? "shown: " : "opened: ") + root.Line), .. closed.Select(root => (after.Hides(root) ? "hidden: " : "closed: ") + root.Line)];
    }

    private bool Hides(KnownRoot root) =>
        root.Visual.Target is { } visual && Hidden.Any(known => ReferenceEquals(known.Target, visual));

    private bool Has(KnownRoot root) =>
        root.Visual.Target is { } visual && Roots.Any(known => ReferenceEquals(known.Visual.Target, visual));
}
