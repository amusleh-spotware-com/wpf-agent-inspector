using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record ContrastKey(Color Text, Color Behind, double Needed, Type Owner);

internal sealed class ContrastReport
{
    private const int ExampleLimit = 3;
    private const int TextLimit = 40;

    private readonly FoldedFindings failures = new();
    private readonly List<string> examples = [];
    private int reviews;

    public int Failures => failures.Uses;

    public void Fail(TextBlock block, Color text, Color behind, double needed)
    {
        var key = TemplateOwner.TypeOf(block) is { } owner ? new ContrastKey(text, behind, needed, owner) : null;

        if (!failures.TryFold(key))
            failures.Add(key, Named(block) + " " + Contrast.Shown(Contrast.Ratio(text, behind)) + " needs " + Contrast.Shown(needed) + Texts.Invariant($" ({text} on {behind})"));
    }

    public void Review(TextBlock block, string doubt)
    {
        reviews++;

        if (examples.Count < ExampleLimit)
            examples.Add(Named(block) + " (" + doubt + ")");
    }

    public IEnumerable<string> Lines(int limit)
    {
        if (failures.Kinds > 0)
            yield return "low contrast (WCAG 2.2, text against the colour painted behind it):";

        foreach (var line in failures.Lines().Take(limit))
            yield return "  " + line;

        if (failures.Kinds > limit)
            yield return Texts.Invariant($"  ... {failures.Kinds - limit} more - raise max= or pass element=");

        if (reviews > 0)
            yield return Texts.Invariant($"contrast needs review: {reviews} texts whose background is not one provable colour - look with screenshot: ") + string.Join(", ", examples) + (reviews > examples.Count ? ", ..." : string.Empty);
    }

    private static string Named(TextBlock block) => Describe.Short(block) + " " + Texts.Quote(block.Text, TextLimit);
}

internal static class ContrastAudit
{
    private const double LargeSize = 24;
    private const double LargeBoldSize = 18.66;

    public static void Check(TextBlock block, ContrastReport report)
    {
        if (block is not { IsEnabled: true, ActualWidth: >= 1, Foreground: { } foreground } || string.IsNullOrWhiteSpace(block.Text))
            return;

        var seen = foreground is SolidColorBrush brush ? Backdrop.Of(block, brush) : new Backdrop(default, default, foreground.GetType().Name + " text", false);

        if (seen.Hidden)
            return;

        if ((seen.Doubt ?? MixedColours(block)) is { } doubt)
            report.Review(block, doubt);
        else
            Judge(block, seen, report);
    }

    private static void Judge(TextBlock block, Backdrop seen, ContrastReport report)
    {
        var text = seen.Text.ToColor();
        var behind = seen.Behind.ToColor();
        var needed = IsLarge(block) ? Contrast.LargeText : Contrast.NormalText;

        if (Contrast.Ratio(text, behind) < needed)
            report.Fail(block, text, behind, needed);
    }

    private static bool IsLarge(TextBlock block) =>
        block.FontSize >= LargeSize || (block.FontSize >= LargeBoldSize && block.FontWeight.ToOpenTypeWeight() >= FontWeights.Bold.ToOpenTypeWeight());

    private static string? MixedColours(TextBlock block) =>
        LogicalTreeHelper.GetChildren(block).OfType<TextElement>().Any(part => part.Background is not null || !ReferenceEquals(part.Foreground, block.Foreground))
            ? "runs with their own colours"
            : null;
}
