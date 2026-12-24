using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace WpfAgentInspector.Agent.Inspection;

internal readonly record struct Backdrop(Paint Text, Paint Behind, string? Doubt, bool Hidden)
{
    public bool IsOpen => Doubt is null && !Hidden && !Behind.IsOpaque;

    public static Backdrop Of(TextBlock block, SolidColorBrush foreground)
    {
        var text = Paint.Of(foreground);
        var seen = new Backdrop(text, default, null, text.Alpha <= 0);

        for (DependencyObject? node = block; node is not null && !seen.Hidden; node = VisualTreeHelper.GetParent(node))
            seen = BackdropLayers.Step(block, node, seen);

        return seen.IsOpen ? seen.Doubted("no opaque background in its window") : seen;
    }

    public Backdrop On(Paint layer) => this with { Text = Text.Over(layer), Behind = Behind.Over(layer) };

    public Backdrop Doubted(string reason) => this with { Doubt = Doubt ?? reason };

    public Backdrop Faded(double opacity) => opacity <= 0
        ? this with { Hidden = true }
        : this with { Text = Text.Faded(opacity), Behind = Behind.Faded(opacity) };
}

internal static class BackdropLayers
{
    public static Backdrop Step(TextBlock block, DependencyObject node, Backdrop seen)
    {
        var painted = seen.IsOpen ? Painted(node, seen) : seen;
        var faded = Faded(node, painted);

        return faded.IsOpen ? SiblingLayers.Under(block, node, faded) : faded;
    }

    private static Backdrop Painted(DependencyObject node, Backdrop seen) => BackgroundOf(node) switch
    {
        SolidColorBrush brush => seen.On(Paint.Of(brush)),
        { Opacity: > 0 } brush => seen.Doubted(brush.GetType().Name + " behind it"),
        _ => DrawsItself(node) ? seen.Doubted("custom drawing behind it") : seen,
    };

    private static Brush? BackgroundOf(DependencyObject node) => node switch
    {
        Border border => border.Background,
        Panel panel => panel.Background,
        TextBlock block => block.Background,
        _ => null,
    };

    private static bool DrawsItself(DependencyObject node) =>
        node is UIElement element and not (Border or Panel or TextBlock) && !VisualTreeHelper.GetContentBounds(element).IsEmpty;

    private static Backdrop Faded(DependencyObject node, Backdrop seen) => node switch
    {
        UIElement { Opacity: <= 0 } => seen.Faded(0),
        UIElement { OpacityMask: not null } => seen.Doubted("opacity mask"),
        UIElement { Effect: not null } element when seen.IsOpen || element.Effect is not DropShadowEffect => seen.Doubted("effect"),
        UIElement { Opacity: < 1 } element => seen.Faded(element.Opacity),
        _ => seen,
    };
}

internal static class SiblingLayers
{
    private const int SiblingLimit = 256;

    public static Backdrop Under(TextBlock block, DependencyObject node, Backdrop seen)
    {
        if (VisualTreeHelper.GetParent(node) is not Panel panel || panel is StackPanel or VirtualizingPanel or WrapPanel or DockPanel)
            return seen;

        if (VisualTreeHelper.GetChildrenCount(panel) > SiblingLimit)
            return seen.Doubted("too many siblings to check for overlap");

        var position = IndexOf(panel, node);

        return position is 0 ? seen : Under(panel, position, block.TransformToAncestor(panel).TransformBounds(new Rect(block.RenderSize)), seen);
    }

    private static Backdrop Under(Panel panel, int position, Rect area, Backdrop seen)
    {
        var result = seen;

        for (var index = position - 1; index >= 0 && result.IsOpen; index--)
        {
            if (VisualTreeHelper.GetChild(panel, index) is UIElement sibling && Paints(sibling))
                result = Layered(sibling, area, result);
        }

        return result;
    }

    private static int IndexOf(Panel panel, DependencyObject node)
    {
        var count = VisualTreeHelper.GetChildrenCount(panel);

        for (var index = 0; index < count; index++)
        {
            if (ReferenceEquals(VisualTreeHelper.GetChild(panel, index), node))
                return index;
        }

        return 0;
    }

    private static Backdrop Layered(UIElement sibling, Rect area, Backdrop seen)
    {
        var offset = VisualTreeHelper.GetOffset(sibling);
        var bounds = new Rect(new Point(offset.X, offset.Y), sibling.RenderSize);

        if (Rect.Intersect(bounds, area) is not { Width: > 1, Height: > 1 })
            return seen;

        return SolidFill(sibling) is { } brush && Rect.Inflate(bounds, 1, 1).Contains(area)
            ? seen.On(Paint.Of(brush).Faded(sibling.Opacity))
            : seen.Doubted("another element between it and its background");
    }

    private static SolidColorBrush? SolidFill(UIElement sibling) => sibling is { Effect: null, OpacityMask: null, RenderTransform.Value.IsIdentity: true }
        ? sibling switch
        {
            Rectangle { Fill: SolidColorBrush fill } => fill,
            Border { Child: null, Background: SolidColorBrush background } => background,
            _ => null,
        }
        : null;

    private static bool Paints(UIElement sibling) => sibling is { IsVisible: true, Opacity: > 0 } && sibling switch
    {
        Image or MediaElement => true,
        Shape shape => Shows(shape.Fill),
        Border border => Shows(border.Background),
        Panel panel => Shows(panel.Background),
        Control control => Shows(control.Background),
        _ => false,
    };

    private static bool Shows(Brush? brush) => brush is { Opacity: > 0 } and not SolidColorBrush { Color.A: 0 };
}
