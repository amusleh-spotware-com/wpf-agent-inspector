namespace WpfAgentInspector.Agent.Inspection;

internal sealed record ComparisonReport(PixelSize Before, PixelSize After, double Scale, PixelDifference Difference)
{
    public const int ListedAreas = 10;

    public bool Same => Difference.Changed is 0 && Before == After;

    public IReadOnlyList<PixelArea> Listed => [.. Difference.Areas.Take(ListedAreas)];

    public string Text(IReadOnlyList<string> owners) =>
        string.Join("\n", new[] { SizeLine(), Summary(), ScaleLine() }.Concat(Listed.Zip(owners, Line)).Concat([HiddenLine()]).Where(static line => line.Length > 0));

    private static string Line(PixelArea area, string owner) =>
        Texts.Invariant($"{area.X},{area.Y} {area.Width}x{area.Height}  {owner}");

    private string SizeLine() =>
        Before == After ? string.Empty : Texts.Invariant($"size changed: {Before} -> {After} px, compared the common {Difference.Compared} px at the top left");

    private string Summary() =>
        Difference.Changed is 0
            ? Texts.Invariant($"same: 0 of {Difference.Total} pixels differ")
            : Texts.Invariant($"changed: {Percent()}% ({Difference.Changed} of {Difference.Total} pixels) in {Difference.Areas.Count} {(Difference.Areas.Count is 1 ? "area" : "areas")}");

    private string Percent() =>
        (100.0 * Difference.Changed / Difference.Total) is >= 0.01 and var percent ? percent.ToString("0.00", CultureInfo.InvariantCulture) : "<0.01";

    private string ScaleLine() =>
        Scale is 1 ? string.Empty : Texts.Invariant($"live picture drawn at {100 * Scale:0.#}% to match the baseline");

    private string HiddenLine() =>
        Difference.Areas.Count > ListedAreas ? Texts.Invariant($"+{Difference.Areas.Count - ListedAreas} smaller areas, outlined in the picture - compare a smaller element= to list them") : string.Empty;
}
