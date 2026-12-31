using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed class WindowEmulation(Window window)
{
    private readonly PresentationSource? source = PresentationSource.FromVisual(window);
    private IReadOnlyList<LongerText> texts = [];
    private SavedSize? size;
    private SavedValue? transform;
    private double scale = 1;
    private double growth = 1;
    private bool limited;

    public string Label { get; } = Describe.Short(window);

    public Dispatcher Dispatcher => window.Dispatcher;

    public bool IsEmulated => source is not { IsDisposed: true } && HasValues;

    private bool HasValues => size is not null || scale > 1 || growth > 1;

    private bool IsClosed => PresentationSource.FromVisual(window) is null;

    public bool Resize(double? width, double? height)
    {
        size ??= new SavedSize(window);
        size.Override(width, height);
        window.UpdateLayout();
        limited = IsOff(width, window.ActualWidth) || IsOff(height, window.ActualHeight);

        return limited;
    }

    public bool Scale(double factor)
    {
        transform?.Restore();
        transform = null;
        scale = factor;

        if (factor > 1)
            transform = Scaled(ContentRoot(), factor);

        window.UpdateLayout();

        return true;
    }

    public bool Lengthen(double factor)
    {
        texts = Restored(texts);
        growth = factor;

        if (factor > 1)
            texts = PseudoText.Apply(window, factor);

        window.UpdateLayout();

        return true;
    }

    public bool Restore()
    {
        if (IsClosed)
            return false;

        texts = Restored(texts);
        transform?.Restore();
        size?.Restore();
        transform = null;
        size = null;
        scale = growth = 1;
        window.UpdateLayout();

        return true;
    }

    public string? Line()
    {
        var parts = new List<string>(3);

        if (size is { Normal: var normal })
            parts.Add("size (was " + Texts.Integer(normal.Width) + "x" + Texts.Integer(normal.Height) + ")" + (limited ? ", not the size asked for: the window's Min/Max size or the screen limits it" : string.Empty));

        if (scale > 1)
            parts.Add(Texts.Invariant($"layout scale {scale:0.##} (not a monitor DPI change)"));

        if (growth > 1)
            parts.Add(Texts.Invariant($"{texts.Count} texts x{growth:0.##}"));

        return parts.Count is 0 || IsClosed ? null : Describe.Node(window) + ": " + string.Join(", ", parts);
    }

    private FrameworkElement ContentRoot() =>
        VisualTreeHelper.GetChildrenCount(window) > 0 && VisualTreeHelper.GetChild(window, 0) is FrameworkElement root
            ? root
            : throw AgentErrors.Unsupported(Describe.Short(window) + " has no visual content to scale yet", "wait for the window to show - wait_for element=Window - then retry");

    private static SavedValue Scaled(FrameworkElement root, double factor)
    {
        var saved = new SavedValue(root, FrameworkElement.LayoutTransformProperty);
        var matrix = root.LayoutTransform.Value;

        matrix.Scale(factor, factor);
        saved.Override(new MatrixTransform(matrix));

        return saved;
    }

    private static IReadOnlyList<LongerText> Restored(IReadOnlyList<LongerText> longer)
    {
        foreach (var text in longer)
            text.Restore();

        return [];
    }

    private static bool IsOff(double? asked, double actual) => asked is { } value && Math.Abs(value - actual) > 1;
}
