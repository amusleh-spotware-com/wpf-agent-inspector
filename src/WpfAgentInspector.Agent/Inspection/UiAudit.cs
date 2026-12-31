using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class AuditReport(int limit)
{
    public int Checked { get; set; }

    public bool Truncated { get; set; }

    public List<string> Clipped { get; } = [];

    public List<string> Outside { get; } = [];

    public List<string> Unnamed { get; } = [];

    public ColorReport Colors { get; } = new();

    public ContrastReport Contrast { get; } = new();

    public CoverReport Covers { get; } = new();

    public void Add(List<string> findings, string line)
    {
        if (findings.Count < limit)
            findings.Add(line);
    }

    public string Render()
    {
        var colors = Colors.OffTheme();
        var uses = colors.Sum(static pair => pair.Value.Uses);
        var header = Texts.Invariant($"audit_ui: {Clipped.Count} clipped text, {Outside.Count} outside the window, {colors.Count} off-theme colours ({uses} uses), {Covers.Controls} covered controls, {Unnamed.Count} unnamed controls, {Contrast.Failures} low contrast - {Checked} elements checked")
            + (Truncated ? " - stopped at the element budget; pass element= to audit one part of the window" : string.Empty);
        var lines = new List<string> { header };

        Section(lines, "clipped text (the text needs more room than it has):", Clipped);
        Section(lines, "outside the window:", Outside);
        Section(lines, "off-theme colours (in no resource dictionary of the app - use a theme resource):", [.. colors.Take(limit).Select(ColorReport.Line)]);
        Section(lines, "unnamed controls (no text, AutomationProperties.Name or ToolTip):", Unnamed);
        lines.AddRange(Covers.Lines(limit).Concat(Contrast.Lines(limit)));

        return string.Join("\n", lines);
    }

    private static void Section(List<string> lines, string title, List<string> findings)
    {
        if (findings.Count is 0)
            return;

        lines.Add(title);
        lines.AddRange(findings.Select(static finding => finding.StartsWith("  ", StringComparison.Ordinal) ? finding : "  " + finding));
    }
}

internal static class UiAudit
{
    private const int NodeBudget = 20000;


    public static bool Run(object scope, AuditReport report) => Run(scope, report, NodeBudget);

    public static bool Run(object scope, AuditReport report, int budget)
    {
        var palette = ResourcePalette.OfApplication();
        var pending = new Stack<object>();

        palette.AddAncestors(scope);
        pending.Push(scope);

        while (pending.Count > 0 && report.Checked < budget)
            Visit(pending, scope as FrameworkElement, palette, report);

        report.Truncated |= pending.Count > 0;

        return true;
    }

    private static void Visit(Stack<object> pending, FrameworkElement? window, ResourcePalette palette, AuditReport report)
    {
        if (pending.Pop() is not FrameworkElement { IsVisible: true } element)
            return;

        palette.AddExisting(element);
        Check(element, window, palette, report);
        CoverAudit.Check(element, report.Covers);
        ElementSelector.PushChildren(pending, element);
    }

    private static void Check(FrameworkElement element, FrameworkElement? window, ResourcePalette palette, AuditReport report)
    {
        report.Checked++;

        if (element is TextBlock text && AuditChecks.ClippedText(text) is { } clipped)
            report.Add(report.Clipped, clipped);

        if (element is TextBlock block)
            ContrastAudit.Check(block, report.Contrast);

        if (window is not null && AuditChecks.Overflow(element, window) is { } outside)
            report.Add(report.Outside, outside);

        if (element is ButtonBase button && AuditChecks.IsUnnamed(button))
            report.Add(report.Unnamed, Describe.Node(button));

        ColorAudit.CheckColors(element, palette, report.Colors);
    }
}

internal static class AuditChecks
{
    private const double Tolerance = 1.0;
    private const double ClipTolerance = 2.0;


    public static string? ClippedText(TextBlock block)
    {
        if (block.Text is not { Length: > 0 } text || block.ActualWidth < Tolerance)
            return null;

        var visible = VisibleSize(block);
        var needed = Measure(block, text, block.TextWrapping is TextWrapping.NoWrap ? double.NaN : visible.Width);
        var width = needed.Width + block.Padding.Left + block.Padding.Right;
        var height = needed.Height + block.Padding.Top + block.Padding.Bottom;

        return width > visible.Width + ClipTolerance || height > visible.Height + ClipTolerance
            ? Describe.Node(block) + Texts.Invariant($" needs {Texts.Integer(width)}x{Texts.Integer(height)}, has {Texts.Integer(visible.Width)}x{Texts.Integer(visible.Height)}")
            : null;
    }

    private static Size VisibleSize(FrameworkElement element)
    {
        var clip = LayoutInformation.GetLayoutClip(element)?.Bounds ?? Rect.Empty;

        return clip.IsEmpty
            ? element.RenderSize
            : new Size(Math.Min(element.ActualWidth, clip.Width), Math.Min(element.ActualHeight, clip.Height));
    }

    private static Size Measure(TextBlock block, string text, double wrapWidth)
    {
        var typeface = new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch);
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, block.FlowDirection, typeface, block.FontSize, Brushes.Black, null, TextOptions.GetTextFormattingMode(block), VisualTreeHelper.GetDpi(block).PixelsPerDip);

        if (!double.IsNaN(wrapWidth))
            formatted.MaxTextWidth = Math.Max(1, wrapWidth);

        return new Size(formatted.WidthIncludingTrailingWhitespace, formatted.Height);
    }

    public static string? Overflow(FrameworkElement element, FrameworkElement window)
    {
        if (ReferenceEquals(element, window) || element.ActualWidth < Tolerance || IsScrolledOrFloating(element, window))
            return null;

        var bounds = element.TransformToAncestor(window).TransformBounds(new Rect(element.RenderSize));
        var right = bounds.Right - window.ActualWidth;
        var bottom = bounds.Bottom - window.ActualHeight;
        var past = Math.Max(Math.Max(right, bottom), Math.Max(-bounds.Left, -bounds.Top));

        return past > Tolerance ? Describe.Node(element) + " extends " + Texts.Integer(past) + " px past the window edge" : null;
    }

    private static bool IsScrolledOrFloating(DependencyObject node, FrameworkElement window)
    {
        for (var current = VisualTreeHelper.GetParent(node); current is not null && !ReferenceEquals(current, window); current = VisualTreeHelper.GetParent(current))
        {
            if (current is ScrollContentPresenter or Canvas or Popup)
                return true;
        }

        return false;
    }

    public static bool IsUnnamed(ButtonBase button) => !HasLabel(button) && !HasText(button);

    private static bool HasLabel(ButtonBase button) =>
        !string.IsNullOrEmpty(Texts.Of(button)) || button.ToolTip is not null || !string.IsNullOrEmpty(System.Windows.Automation.AutomationProperties.GetName(button));

    private static bool HasText(DependencyObject node) =>
        TreeChildren.VisualChildren(node).OfType<DependencyObject>().Any(static child => child is TextBlock { Text.Length: > 0 } || child is AccessText { Text.Length: > 0 } || HasText(child));

}

internal static class ColorAudit
{
    private static readonly DependencyProperty[] ControlBrushes = [Control.BackgroundProperty, Control.ForegroundProperty, Control.BorderBrushProperty];
    private static readonly DependencyProperty[] BorderBrushes = [Border.BackgroundProperty, Border.BorderBrushProperty];
    private static readonly DependencyProperty[] TextBrushes = [TextBlock.ForegroundProperty, TextBlock.BackgroundProperty];
    private static readonly DependencyProperty[] PanelBrushes = [Panel.BackgroundProperty];
    private static readonly DependencyProperty[] ShapeBrushes = [Shape.FillProperty, Shape.StrokeProperty];

    public static void CheckColors(FrameworkElement element, ResourcePalette palette, ColorReport report)
    {
        foreach (var property in BrushesOf(element))
        {
            if (element.GetValue(property) is not SolidColorBrush brush || palette.Contains(brush.Color))
                continue;

            if (IsBoundToData(element, property))
                report.Learn(brush.Color);
            else if (IsAuthored(element, property))
                report.Add(brush.Color, element, property);
        }
    }

    private static DependencyProperty[] BrushesOf(FrameworkElement element) => element switch
    {
        Control => ControlBrushes,
        Border => BorderBrushes,
        TextBlock => TextBrushes,
        Panel => PanelBrushes,
        Shape => ShapeBrushes,
        _ => [],
    };

    private static bool IsBoundToData(FrameworkElement element, DependencyProperty property) =>
        BindingOperations.GetBindingExpressionBase(element, property) is { } expression && !PassesOnABrush(expression);

    private static bool PassesOnABrush(BindingExpressionBase expression) =>
        expression is BindingExpression { ResolvedSource: UIElement, ResolvedSourcePropertyName: "Background" or "Foreground" or "BorderBrush" or "Fill" or "Stroke" };

    private static bool IsAuthored(FrameworkElement element, DependencyProperty property)
    {
        var source = DependencyPropertyHelper.GetValueSource(element, property);

        return !source.IsExpression && source.BaseValueSource switch
        {
            BaseValueSource.Local or BaseValueSource.Style or BaseValueSource.StyleTrigger or BaseValueSource.ImplicitStyleReference => true,
            BaseValueSource.ParentTemplate or BaseValueSource.ParentTemplateTrigger => IsAuthoredInTemplate(element, property),
            _ => false,
        };
    }

    private static bool ShowsABrushOf(Control owner, object brush) =>
            Array.Exists(BrushesOf(owner), property => ReferenceEquals(owner.GetValue(property), brush));

    private static bool IsAuthoredInTemplate(FrameworkElement element, DependencyProperty property) =>
            element.TemplatedParent is Control owner
            && DependencyPropertyHelper.GetValueSource(owner, Control.TemplateProperty).BaseValueSource is not BaseValueSource.DefaultStyle
            && !ShowsABrushOf(owner, element.GetValue(property));
}
