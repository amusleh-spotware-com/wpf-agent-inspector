using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WpfAgentInspector.Agent.Inspection;

internal readonly record struct PixelSize(int Width, int Height)
{
    public int Longest => Math.Max(Width, Height);

    public override string ToString() => Texts.Invariant($"{Width}x{Height}");
}

internal sealed record PixelBuffer(byte[] Pixels, PixelSize Size)
{
    public const int BytesPerPixel = 4;

    public int Stride => Size.Width * BytesPerPixel;

    public static PixelBuffer Of(BitmapSource source)
    {
        var converted = source.Format == PixelFormats.Pbgra32 ? source : new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
        var buffer = new PixelBuffer(new byte[converted.PixelWidth * BytesPerPixel * converted.PixelHeight], new PixelSize(converted.PixelWidth, converted.PixelHeight));

        converted.CopyPixels(buffer.Pixels, buffer.Stride, 0);

        return buffer;
    }

    public BitmapSource ToBitmap(double dpi) =>
        BitmapSource.Create(Size.Width, Size.Height, dpi, dpi, PixelFormats.Pbgra32, null, Pixels, Stride);
}
