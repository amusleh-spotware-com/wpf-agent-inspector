namespace WpfAgentInspector.Agent.Inspection;

internal sealed record PixelDifference(PixelSize Compared, long Changed, IReadOnlyList<PixelArea> Areas)
{
    public const int Tolerance = 8;

    public long Total => (long)Compared.Width * Compared.Height;

    public static PixelDifference Between(PixelBuffer before, PixelBuffer after)
    {
        var common = new PixelSize(Math.Min(before.Size.Width, after.Size.Width), Math.Min(before.Size.Height, after.Size.Height));
        var grid = new ChangeGrid(common);

        for (var y = 0; y < common.Height; y++)
            MarkRow(before, after, y, grid);

        var areas = grid.DrainAreas();

        return new PixelDifference(common, areas.Sum(static area => (long)area.Changed), areas);
    }

    private static void MarkRow(PixelBuffer before, PixelBuffer after, int y, ChangeGrid grid)
    {
        var width = Math.Min(before.Size.Width, after.Size.Width);
        var left = y * before.Stride;
        var right = y * after.Stride;

        for (var x = 0; x < width; x++, left += PixelBuffer.BytesPerPixel, right += PixelBuffer.BytesPerPixel)
        {
            if (Differs(before.Pixels, left, after.Pixels, right))
                grid.Mark(x, y);
        }
    }

    private static bool Differs(byte[] before, int left, byte[] after, int right) =>
        Math.Abs(before[left] - after[right]) > Tolerance
        || Math.Abs(before[left + 1] - after[right + 1]) > Tolerance
        || Math.Abs(before[left + 2] - after[right + 2]) > Tolerance
        || Math.Abs(before[left + 3] - after[right + 3]) > Tolerance;
}
