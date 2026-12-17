using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class LayoutReport
{
    public static string Of(object target)
    {
        var element = target as FrameworkElement ?? throw AgentErrors.Unsupported(Describe.Short(target) + " is not a FrameworkElement, so it has no layout", "pass a control or panel");
        var lines = new List<string>
        {
            Describe.Short(element),
            "actual: " + Size(element.ActualWidth, element.ActualHeight) + "  desired: " + Size(element.DesiredSize.Width, element.DesiredSize.Height) + "  render: " + Size(element.RenderSize.Width, element.RenderSize.Height),
            "width=" + Texts.Integer(element.Width) + " height=" + Texts.Integer(element.Height) + " min=" + Size(element.MinWidth, element.MinHeight) + " max=" + Size(element.MaxWidth, element.MaxHeight),
            "margin=" + ValueText.Format(element.Margin) + Padding(element) + " align=" + element.HorizontalAlignment + "/" + element.VerticalAlignment,
            "visibility=" + element.Visibility + " visible=" + element.IsVisible + " clipToBounds=" + element.ClipToBounds + " opacity=" + element.Opacity.ToString("0.##", CultureInfo.InvariantCulture),
            "layout slot: " + RectText(LayoutInformation.GetLayoutSlot(element)) + "  layout clip: " + (LayoutInformation.GetLayoutClip(element) is { } clip ? RectText(clip.Bounds) + " (clipped)" : "none"),
            "transforms: render=" + TransformText(element.RenderTransform) + " layout=" + TransformText(element.LayoutTransform),
        };

        lines.AddRange(Placement(element));
        lines.AddRange(PanelFacts(element));

        return string.Join("\n", lines);
    }

    private static IEnumerable<string> Placement(FrameworkElement element)
    {
        if (Window.GetWindow(element) is { } window && !ReferenceEquals(window, element) && element.IsVisible)
            yield return "in window: " + RectText(element.TransformToAncestor(window).TransformBounds(new Rect(element.RenderSize))) + " of " + Describe.Short(window);

        if (PresentationSource.FromVisual(element) is not null && element.IsVisible)
        {
            var origin = element.PointToScreen(new Point(0, 0));

            yield return Texts.Invariant($"on screen: ({origin.X:0},{origin.Y:0}) px");
        }
    }

    private static IEnumerable<string> PanelFacts(FrameworkElement element)
    {
        if (VisualTreeHelper.GetParent(element) is Grid)
            yield return Texts.Invariant($"grid: row={Grid.GetRow(element)} column={Grid.GetColumn(element)} rowSpan={Grid.GetRowSpan(element)} columnSpan={Grid.GetColumnSpan(element)}");

        if (VisualTreeHelper.GetParent(element) is Canvas)
            yield return "canvas: left=" + Texts.Integer(Canvas.GetLeft(element)) + " top=" + Texts.Integer(Canvas.GetTop(element));

        if (VisualTreeHelper.GetParent(element) is DockPanel)
            yield return "dock: " + DockPanel.GetDock(element);

        if (Panel.GetZIndex(element) is not 0 and var zIndex)
            yield return "z-index: " + zIndex.ToString(CultureInfo.InvariantCulture);
    }

    private static string Padding(FrameworkElement element) => element switch
    {
        Control control => " padding=" + ValueText.Format(control.Padding),
        Border border => " padding=" + ValueText.Format(border.Padding),
        _ => string.Empty,
    };

    private static string Size(double width, double height) => Texts.Integer(width) + "x" + Texts.Integer(height);

    private static string RectText(Rect rect) =>
        rect.IsEmpty ? "empty" : Texts.Invariant($"({rect.X:0},{rect.Y:0}) {Texts.Integer(rect.Width)}x{Texts.Integer(rect.Height)}");

    private static string TransformText(Transform? transform) =>
        transform is null || transform.Value.IsIdentity ? "identity" : transform.GetType().Name + " " + transform.Value.ToString(CultureInfo.InvariantCulture);
}
