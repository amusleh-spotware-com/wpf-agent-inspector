using System.Windows;
using System.Windows.Media;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class MouseHits
{
    public static DependencyObject? Topmost(Visual root, Point local)
    {
        DependencyObject? topmost = null;

        VisualTreeHelper.HitTest(root, SkipInvisible, result =>
        {
            topmost = result.VisualHit;

            return HitTestResultBehavior.Stop;
        }, new PointHitTestParameters(local));

        return topmost;
    }

    public static DependencyObject? InFrontOf(DependencyObject target, Visual root, Point local)
    {
        DependencyObject? first = null;
        var isReached = false;

        VisualTreeHelper.HitTest(root, SkipInvisible, result =>
        {
            first ??= result.VisualHit;
            isReached = IsWithin(result.VisualHit, target);

            return isReached ? HitTestResultBehavior.Stop : HitTestResultBehavior.Continue;
        }, new PointHitTestParameters(local));

        return isReached && first is not null && !IsWithin(first, target) ? first : null;
    }

    public static DependencyObject OwnerOf(DependencyObject hit)
    {
        var current = hit;

        while (Describe.IsTemplatePart(current) && TreeChildren.Parent(current) is { } parent)
            current = parent;

        return current;
    }

    public static bool IsWithin(DependencyObject node, DependencyObject owner)
    {
        for (var current = node; current is not null; current = TreeChildren.Parent(current))
        {
            if (ReferenceEquals(current, owner))
                return true;
        }

        return false;
    }

    private static HitTestFilterBehavior SkipInvisible(DependencyObject candidate) => candidate switch
    {
        UIElement { IsHitTestVisible: false } or UIElement { IsVisible: false } => HitTestFilterBehavior.ContinueSkipSelfAndChildren,
        _ => HitTestFilterBehavior.Continue,
    };
}

internal static class MouseCover
{
    public static bool Matters(string action) =>
        action is "click" or "invoke" or "toggle" or "expand" or "collapse" or "select" or "add-to-selection" or "remove-from-selection";

    public static Task<string> NoteAsync(object target, bool matters, CancellationToken cancellationToken) =>
        matters ? Ui.OnAsync(target, () => Note(target), cancellationToken) : Task.FromResult(string.Empty);

    public static DependencyObject? Over(UIElement element)
    {
        if (PresentationSource.FromVisual(element)?.RootVisual is not UIElement root)
            return null;

        var centre = element.TranslatePoint(PointerTarget.CenterOf(element), root);

        if (!new Rect(root.RenderSize).Contains(centre) || MouseHits.InFrontOf(element, root, centre) is not { } hit)
            return null;

        var owner = MouseHits.OwnerOf(hit);

        return MouseHits.IsWithin(element, owner) ? hit : owner;
    }

    private static string Note(object target) => target is UIElement element && Over(element) is { } cover
        ? "\ncovered by " + Describe.Short(cover) + " at its centre - a user's click there does not reach the target"
        : string.Empty;
}
