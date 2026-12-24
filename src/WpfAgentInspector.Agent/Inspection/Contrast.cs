using System.Windows.Media;

namespace WpfAgentInspector.Agent.Inspection;

internal static class Contrast
{
    public const double NormalText = 4.5;
    public const double LargeText = 3.0;

    public static double Ratio(Color first, Color second)
    {
        var one = Luminance(first);
        var other = Luminance(second);

        return (Math.Max(one, other) + 0.05) / (Math.Min(one, other) + 0.05);
    }

    public static string Shown(double ratio) => (Math.Floor(ratio * 10) / 10).ToString("0.#", CultureInfo.InvariantCulture) + ":1";

    private static double Luminance(Color color) =>
        (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

    private static double Linear(byte channel)
    {
        var value = channel / 255.0;

        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}

internal readonly record struct Paint(double Alpha, double Red, double Green, double Blue)
{
    public bool IsOpaque => Alpha > 0.999;

    public static Paint Of(SolidColorBrush brush)
    {
        var color = brush.Color;

        return new Paint(1, color.R, color.G, color.B).Faded(color.A / 255.0 * Math.Max(0, Math.Min(1, brush.Opacity)));
    }

    public Paint Faded(double opacity) => new(Alpha * opacity, Red * opacity, Green * opacity, Blue * opacity);

    public Paint Over(Paint below)
    {
        var rest = below.Faded(1 - Alpha);

        return new Paint(Alpha + rest.Alpha, Red + rest.Red, Green + rest.Green, Blue + rest.Blue);
    }

    public Color ToColor() => Color.FromRgb(Channel(Red), Channel(Green), Channel(Blue));

    private static byte Channel(double value) => (byte)Math.Round(Math.Max(0, Math.Min(255, value)));
}
