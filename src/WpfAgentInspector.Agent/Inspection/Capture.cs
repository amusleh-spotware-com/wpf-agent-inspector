using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal readonly record struct Snapshot(string Text, byte[] Png);

internal static class Capture
{
    private const double StandardDpi = 96;
    private const int MaxPng = 32 * 1024 * 1024;

    public static Snapshot Png(object target, int maxSize)
    {
        var visual = target as Visual ?? throw AgentErrors.Unsupported(Describe.Short(target) + " is not a visual, so it cannot be rendered", "pass a UI element or window");
        var subject = visual is Window && VisualTreeHelper.GetChildrenCount(visual) > 0 ? (Visual)VisualTreeHelper.GetChild(visual, 0) : visual;
        var size = subject is UIElement element ? element.RenderSize : VisualTreeHelper.GetDescendantBounds(subject).Size;

        if (size.IsEmpty || size.Width < 1 || size.Height < 1)
            throw AgentErrors.Failed(Describe.Short(target) + " has no rendered size", "it is collapsed, hidden or not laid out yet - check get_layout");

        var dpi = VisualTreeHelper.GetDpi(subject);
        var scale = Math.Min(1.0, maxSize / Math.Max(size.Width * dpi.DpiScaleX, size.Height * dpi.DpiScaleY));
        var bitmap = Render(subject, size, dpi.DpiScaleX * scale, dpi.DpiScaleY * scale, Background(visual));
        var png = Encode(bitmap);

        if (png.Length > MaxPng)
            throw AgentErrors.Failed(Texts.Invariant($"the PNG is {png.Length / (1024 * 1024)} MB, over the 32 MB reply limit"), "lower maxSize=, or capture a smaller element");
        var text = Texts.Invariant($"{Describe.Short(target)} {Texts.Integer(size.Width)}x{Texts.Integer(size.Height)} dip -> {bitmap.PixelWidth}x{bitmap.PixelHeight} px png {(png.Length + 1023) / 1024} KB");

        return new Snapshot(text, png);
    }

    private static RenderTargetBitmap Render(Visual subject, Size size, double scaleX, double scaleY, Brush background)
    {
        var bitmap = new RenderTargetBitmap(
            Math.Max(1, (int)Math.Ceiling(size.Width * scaleX)),
            Math.Max(1, (int)Math.Ceiling(size.Height * scaleY)),
            StandardDpi * scaleX,
            StandardDpi * scaleY,
            PixelFormats.Pbgra32);
        var drawing = new DrawingVisual();
        var content = VisualTreeHelper.GetDescendantBounds(subject);

        using (var context = drawing.RenderOpen())
        {
            context.DrawRectangle(background, null, new Rect(size));

            if (!content.IsEmpty)
                context.DrawRectangle(new VisualBrush(subject) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, content);
        }

        bitmap.Render(drawing);

        return bitmap;
    }

    private static SolidColorBrush Background(Visual visual) => visual switch
    {
        System.Windows.Controls.Control { Background: SolidColorBrush { Color.A: > 0 } brush } => brush,
        System.Windows.Controls.Panel { Background: SolidColorBrush { Color.A: > 0 } brush } => brush,
        _ => Brushes.White,
    };

    private static byte[] Encode(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();

        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using var stream = new MemoryStream();

        encoder.Save(stream);

        return stream.ToArray();
    }
}
