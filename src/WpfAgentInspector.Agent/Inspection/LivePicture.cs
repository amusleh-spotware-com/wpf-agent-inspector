using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record LivePicture(BitmapSource Bitmap, Visual Subject, double Scale, double PixelsPerDip)
{
    private const double PngDpiPrecision = 0.026;

    public static LivePicture Like(BaselinePicture baseline, object target)
    {
        var surface = CaptureSurface.Of(target);
        var scale = ScaleOf(baseline, surface);
        var pixels = surface.PixelsAt(scale);

        if (pixels.Longest > Capture.LongestSide)
            throw AgentErrors.Failed(Texts.Invariant($"{Describe.Short(target)} is now {pixels} px, over {Capture.LongestSide}"), "save a new baseline with screenshot path=, or compare a smaller element=");

        var bitmap = Capture.Render(surface, scale);

        bitmap.Freeze();

        return new LivePicture(bitmap, surface.Subject, scale, surface.Dpi.DpiScaleX * scale);
    }

    public Rect Dips(PixelArea area) =>
        new(area.X / PixelsPerDip, area.Y / PixelsPerDip, area.Width / PixelsPerDip, area.Height / PixelsPerDip);

    private static double ScaleOf(BaselinePicture baseline, CaptureSurface surface)
    {
        var dpi = Capture.StandardDpi * surface.Dpi.DpiScaleX;
        var sameLongestSide = baseline.Buffer.Size.Longest / surface.LongestPixels;

        return surface.PixelsAt(1) == baseline.Buffer.Size || Matches(1) ? 1
            : Matches(sameLongestSide) ? sameLongestSide
            : baseline.Dpi / dpi;

        bool Matches(double scale) => Math.Abs((dpi * scale) - baseline.Dpi) <= PngDpiPrecision;
    }
}
