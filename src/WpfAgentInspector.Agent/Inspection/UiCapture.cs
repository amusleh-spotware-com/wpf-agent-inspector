namespace WpfAgentInspector.Agent.Inspection;

internal sealed record RootCapture(object Visual, List<ElementState> Nodes, bool Cut);

internal sealed record UiCapture(IReadOnlyList<RootCapture> Roots, int Skipped)
{
    public RootCapture? Find(object visual) => Roots.FirstOrDefault(root => ReferenceEquals(root.Visual, visual));

    public KnownRoots Known() =>
        new([.. Roots.Select(static root => new KnownRoot(new WeakReference(root.Visual), root.Nodes[0].Line()))], Skipped);
}

internal sealed record KnownRoot(WeakReference Visual, string Line);

internal sealed record KnownRoots(IReadOnlyList<KnownRoot> Roots, int Skipped)
{
    public List<string> ChangesTo(KnownRoots after)
    {
        IEnumerable<KnownRoot> opened = Skipped > 0 ? [] : after.Roots.Where(root => !Has(root));
        IEnumerable<KnownRoot> closed = after.Skipped > 0 ? [] : Roots.Where(root => !after.Has(root));

        return [.. opened.Select(static root => "opened: " + root.Line), .. closed.Select(static root => "closed: " + root.Line)];
    }

    private bool Has(KnownRoot root) =>
        root.Visual.Target is { } visual && Roots.Any(known => ReferenceEquals(known.Visual.Target, visual));
}
