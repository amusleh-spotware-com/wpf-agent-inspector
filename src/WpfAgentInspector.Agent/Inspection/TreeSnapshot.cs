using System.Windows;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record TreeCapture(List<string> Lines, bool Partial, object Root);

internal static class TreeSnapshot
{
    private const int Depth = 60;
    private const int Limit = 3000;
    private const int Shown = 40;

    public static TreeCapture Capture(object root)
    {
        var writer = new TreeWriter(new TreeOptions(TreeKind.Visual, Depth, Limit, false));

        writer.Write(root, 0, null);

        return new TreeCapture([.. writer.Render(1).Split('\n').Skip(1).Select(static line => line.Trim()).Where(static line => line.Length > 0)], writer.Truncated, root);
    }

    public static string Diff(TreeCapture before, TreeCapture after)
    {
        var removed = Missing(before.Lines, after.Lines);
        var added = Missing(after.Lines, before.Lines);
        var partial = before.Partial || after.Partial ? "\n(partial: the window has more than " + Limit.ToString(CultureInfo.InvariantCulture) + " nodes, so a change further down is not compared)" : string.Empty;

        if (removed.Count is 0 && added.Count is 0)
            return "changed: nothing in the window's tree" + partial;

        var lines = new List<string> { "changed: +" + added.Count.ToString(CultureInfo.InvariantCulture) + " -" + removed.Count.ToString(CultureInfo.InvariantCulture) };

        lines.AddRange(removed.Take(Shown).Select(static line => "- " + line));
        lines.AddRange(added.Take(Shown).Select(static line => "+ " + line));

        return string.Join("\n", lines) + partial;
    }

    private static List<string> Missing(List<string> source, List<string> other)
    {
        var remaining = new Dictionary<string, int>(other.Count, StringComparer.Ordinal);

        foreach (var line in other)
            remaining[line] = remaining.TryGetValue(line, out var seen) ? seen + 1 : 1;

        var missing = new List<string>();

        foreach (var line in source)
        {
            if (remaining.TryGetValue(line, out var count) && count > 0)
                remaining[line] = count - 1;
            else
                missing.Add(line);
        }

        return missing;
    }

    private static object RootOf(object target)
    {
        if (target is not DependencyObject node)
            return target;

        if (Window.GetWindow(node) is { } window)
            return window;

        while (TreeChildren.Parent(node) is { } parent)
            node = parent;

        return node;
    }

    public static async Task<TreeCapture?> BeforeAsync(bool wanted, object target, CancellationToken cancellationToken) =>
        wanted ? await Hosting.Ui.OnAsync(target, () => Capture(RootOf(target)), cancellationToken).ConfigureAwait(false) : null;

    public static async Task<string> ChangesAsync(TreeCapture? before, CancellationToken cancellationToken) =>
        before is null ? string.Empty : "\n" + await Hosting.Ui.OnAsync(before.Root, () => Diff(before, Capture(before.Root)), cancellationToken).ConfigureAwait(false);
}
