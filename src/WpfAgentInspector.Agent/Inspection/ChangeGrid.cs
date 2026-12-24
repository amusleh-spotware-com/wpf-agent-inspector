namespace WpfAgentInspector.Agent.Inspection;

internal readonly record struct PixelArea(int X, int Y, int Width, int Height, int Changed);

internal sealed class ChangeGrid(PixelSize size)
{
    private const int CellSize = 16;

    private readonly int columns = CellsAcross(size.Width);
    private readonly int rows = CellsAcross(size.Height);
    private readonly ChangedBox[] cells = new ChangedBox[CellsAcross(size.Width) * CellsAcross(size.Height)];
    private readonly Stack<int> pending = new();

    public void Mark(int x, int y)
    {
        var cell = (y / CellSize * columns) + (x / CellSize);

        cells[cell] = cells[cell].Union(new ChangedBox(x, y, x, y, 1));
    }

    public IReadOnlyList<PixelArea> DrainAreas()
    {
        var areas = new List<PixelArea>();

        for (var cell = 0; cell < cells.Length; cell++)
        {
            if (cells[cell].Changed > 0)
                areas.Add(DrainFrom(cell).ToArea());
        }

        return [.. areas.OrderByDescending(static area => (long)area.Width * area.Height).ThenBy(static area => area.Y).ThenBy(static area => area.X)];
    }

    private static int CellsAcross(int pixels) => (pixels + CellSize - 1) / CellSize;

    private ChangedBox DrainFrom(int start)
    {
        var box = Take(start);

        while (pending.Count > 0)
            box = box.Union(TakeAround(pending.Pop()));

        return box;
    }

    private ChangedBox TakeAround(int cell)
    {
        var box = default(ChangedBox);
        var lastRow = Math.Min(rows - 1, (cell / columns) + 1);
        var lastColumn = Math.Min(columns - 1, (cell % columns) + 1);

        for (var row = Math.Max(0, (cell / columns) - 1); row <= lastRow; row++)
        {
            for (var column = Math.Max(0, (cell % columns) - 1); column <= lastColumn; column++)
                box = box.Union(Take((row * columns) + column));
        }

        return box;
    }

    private ChangedBox Take(int cell)
    {
        var box = cells[cell];

        if (box.Changed > 0)
        {
            cells[cell] = default;
            pending.Push(cell);
        }

        return box;
    }

    private readonly record struct ChangedBox(int Left, int Top, int Right, int Bottom, int Changed)
    {
        public ChangedBox Union(ChangedBox other) =>
            Changed is 0 ? other
            : other.Changed is 0 ? this
            : new(Math.Min(Left, other.Left), Math.Min(Top, other.Top), Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom), Changed + other.Changed);

        public PixelArea ToArea() => new(Left, Top, Right - Left + 1, Bottom - Top + 1, Changed);
    }
}
