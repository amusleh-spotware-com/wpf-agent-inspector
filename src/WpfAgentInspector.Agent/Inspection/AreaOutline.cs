namespace WpfAgentInspector.Agent.Inspection;

internal static class AreaOutline
{
    private const int Thickness = 2;
    private static readonly byte[] Red = [0x23, 0x11, 0xE8, 0xFF];

    public static void Draw(PixelBuffer picture, PixelArea area)
    {
        for (var ring = 1; ring <= Thickness; ring++)
        {
            var left = Math.Max(0, area.X - ring);
            var top = Math.Max(0, area.Y - ring);
            var right = Math.Min(picture.Size.Width - 1, area.X + area.Width - 1 + ring);
            var bottom = Math.Min(picture.Size.Height - 1, area.Y + area.Height - 1 + ring);

            DrawBox(picture, left, top, right, bottom);
        }
    }

    private static void DrawBox(PixelBuffer picture, int left, int top, int right, int bottom)
    {
        for (var x = left; x <= right; x++)
        {
            Paint(picture, x, top);
            Paint(picture, x, bottom);
        }

        for (var y = top; y <= bottom; y++)
        {
            Paint(picture, left, y);
            Paint(picture, right, y);
        }
    }

    private static void Paint(PixelBuffer picture, int x, int y) =>
        Red.CopyTo(picture.Pixels, (y * picture.Stride) + (x * PixelBuffer.BytesPerPixel));
}
