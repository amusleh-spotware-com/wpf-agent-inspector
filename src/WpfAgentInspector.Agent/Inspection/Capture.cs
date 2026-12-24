using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal readonly record struct Snapshot(string Text, byte[] Png);

internal static class Capture
{
    public const double StandardDpi = 96;
    public const int LongestSide = 4096;
    public const int MaxPng = 32 * 1024 * 1024;

    public static Snapshot Png(object target, int maxSize)
    {
        var surface = CaptureSurface.Of(target);
        var bitmap = Render(surface, Math.Min(1.0, maxSize / surface.LongestPixels));
        var png = Encode(bitmap);
        var text = Texts.Invariant($"{Describe.Short(target)} {Texts.Integer(surface.Size.Width)}x{Texts.Integer(surface.Size.Height)} dip -> {bitmap.PixelWidth}x{bitmap.PixelHeight} px png {(png.Length + 1023) / 1024} KB");

        return new Snapshot(text, png);
    }

    public static RenderTargetBitmap Render(CaptureSurface surface, double scale)
    {
        var pixels = surface.PixelsAt(scale);
        var bitmap = new RenderTargetBitmap(pixels.Width, pixels.Height, StandardDpi * surface.Dpi.DpiScaleX * scale, StandardDpi * surface.Dpi.DpiScaleY * scale, PixelFormats.Pbgra32);
        var drawing = new DrawingVisual();
        var content = VisualTreeHelper.GetDescendantBounds(surface.Subject);

        using (var context = drawing.RenderOpen())
        {
            context.DrawRectangle(surface.Background, null, new Rect(surface.Size));

            if (!content.IsEmpty)
                context.DrawRectangle(new VisualBrush(surface.Subject) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, content);
        }

        bitmap.Render(drawing);

        return bitmap;
    }

    public static byte[] Encode(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();

        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using var stream = new MemoryStream();

        encoder.Save(stream);

        return stream.Length > MaxPng
            ? throw AgentErrors.Failed(Texts.Invariant($"the PNG is {stream.Length / (1024 * 1024)} MB, over the 32 MB reply limit"), "lower maxSize=, or capture a smaller element")
            : stream.ToArray();
    }
}
