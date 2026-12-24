using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WpfAgentInspector.Agent.Inspection;

internal static class NestedPaint
{
    public static bool Covers(UIElement sibling, Visual panel, Rect area) =>
        Overlaps(sibling, panel, VisualTreeHelper.GetDescendantBounds(sibling), area) && AnyChild(sibling, panel, area);

    public static bool PaintsItself(UIElement element) => element switch
    {
        Image or MediaElement => true,
        Shape shape => Shows(shape.Fill),
        Border border => Shows(border.Background),
        Panel panel => Shows(panel.Background),
        Control control => Shows(control.Background),
        TextBlock => false,
        _ => !VisualTreeHelper.GetContentBounds(element).IsEmpty,
    };

    private static bool AnyChild(DependencyObject parent, Visual panel, Rect area)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);

        for (var index = 0; index < count; index++)
        {
            if (Paints(VisualTreeHelper.GetChild(parent, index), panel, area))
                return true;
        }

        return false;
    }

    private static bool Paints(DependencyObject node, Visual panel, Rect area) => node switch
    {
        UIElement { IsVisible: false } or UIElement { Opacity: <= 0 } => false,
        UIElement element when PaintsItself(element) && Overlaps(element, panel, new Rect(element.RenderSize), area) => true,
        Visual => AnyChild(node, panel, area),
        _ => false,
    };

    private static bool Overlaps(UIElement element, Visual panel, Rect bounds, Rect area) =>
        !bounds.IsEmpty && Rect.Intersect(element.TransformToAncestor(panel).TransformBounds(bounds), area) is { Width: > 1, Height: > 1 };

    private static bool Shows(Brush? brush) => brush is { Opacity: > 0 } and not SolidColorBrush { Color.A: 0 };
}
