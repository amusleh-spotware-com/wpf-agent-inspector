using System.Windows;
using System.Windows.Media;

namespace WpfAgentInspector.Agent.Inspection;

internal static class AreaOwners
{
    private const double EdgeSlack = 1;
    private const int NodeLimit = 20_000;

    public static IReadOnlyList<string> Of(object target, Visual subject, IReadOnlyList<Rect> areas)
    {
        var owners = new Candidate[areas.Count];
        var pending = new Stack<Candidate>();

        pending.Push(new Candidate(subject, 1));

        for (var visited = 0; pending.Count > 0 && visited < NodeLimit; visited++)
        {
            var candidate = pending.Pop();

            Claim(candidate, subject, areas, owners);
            PushChildren(candidate, pending);
        }

        return [.. owners.Select(owner => Describe.Node(Owned(owner.Node, target)))];
    }

    private static void Claim(Candidate candidate, Visual subject, IReadOnlyList<Rect> areas, Candidate[] owners)
    {
        if (candidate.Node is not UIElement element)
            return;

        var bounds = element.TransformToAncestor(subject).TransformBounds(new Rect(element.RenderSize));

        bounds.Inflate(EdgeSlack, EdgeSlack);

        for (var index = 0; index < owners.Length; index++)
        {
            if (candidate.Depth > owners[index].Depth && bounds.Contains(areas[index]))
                owners[index] = candidate;
        }
    }

    private static void PushChildren(Candidate parent, Stack<Candidate> pending)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent.Node); index++)
        {
            if (VisualTreeHelper.GetChild(parent.Node, index) is Visual child and not UIElement { Visibility: not Visibility.Visible })
                pending.Push(new Candidate(child, parent.Depth + 1));
        }
    }

    private static object Owned(DependencyObject? deepest, object target)
    {
        var current = deepest;

        while (current is not null && !ReferenceEquals(current, target) && Describe.IsTemplatePart(current))
            current = TreeChildren.Parent(current);

        return current ?? target;
    }

    private readonly record struct Candidate(Visual Node, int Depth);
}
