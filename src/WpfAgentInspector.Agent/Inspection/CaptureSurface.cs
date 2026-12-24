using System.Windows;
using System.Windows.Media;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record CaptureSurface(Visual Subject, Size Size, DpiScale Dpi, Brush Background)
{
    private const double RoundingSlack = 0.0001;

    public double LongestPixels => Math.Max(Size.Width * Dpi.DpiScaleX, Size.Height * Dpi.DpiScaleY);

    public static CaptureSurface Of(object target)
    {
        var visual = target as Visual ?? throw AgentErrors.Unsupported(Describe.Short(target) + " is not a visual, so it cannot be rendered", "pass a UI element or window");
        var subject = visual is Window && VisualTreeHelper.GetChildrenCount(visual) > 0 ? (Visual)VisualTreeHelper.GetChild(visual, 0) : visual;
        var size = subject is UIElement element ? element.RenderSize : VisualTreeHelper.GetDescendantBounds(subject).Size;

        return size.IsEmpty || size.Width < 1 || size.Height < 1
            ? throw AgentErrors.Failed(Describe.Short(target) + " has no rendered size", "it is collapsed, hidden or not laid out yet - check get_layout")
            : new CaptureSurface(subject, size, VisualTreeHelper.GetDpi(subject), BackgroundOf(visual));
    }

    public PixelSize PixelsAt(double scale) => new(Pixels(Size.Width * Dpi.DpiScaleX * scale), Pixels(Size.Height * Dpi.DpiScaleY * scale));

    private static int Pixels(double exact) => Math.Max(1, (int)Math.Ceiling(exact - RoundingSlack));

    private static SolidColorBrush BackgroundOf(Visual visual) => visual switch
    {
        System.Windows.Controls.Control { Background: SolidColorBrush { Color.A: > 0 } brush } => brush,
        System.Windows.Controls.Panel { Background: SolidColorBrush { Color.A: > 0 } brush } => brush,
        _ => Brushes.White,
    };
}
