using System.Windows;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class PointerTarget
{
    public static UIElement ElementOf(object target) =>
        target as UIElement ?? throw AgentErrors.Unsupported(Describe.Short(target) + " is not a UI element", "click a control");

    public static Point CenterOf(UIElement element) => new(element.RenderSize.Width / 2, element.RenderSize.Height / 2);

    public static Point OnScreen(UIElement element) =>
        PresentationSource.FromVisual(element) is null
            ? throw AgentErrors.Failed(Describe.Short(element) + " is not on screen", "open the window or tab that shows it, then retry")
            : element.PointToScreen(CenterOf(element));

    public static IInputElement HitOf(UIElement element) => element.InputHitTest(CenterOf(element)) ?? element;

    public static IEnumerable<DependencyObject> SelfAndAncestors(IInputElement source)
    {
        for (var current = source as DependencyObject; current is not null; current = TreeChildren.Parent(current))
            yield return current;
    }
}
