using System.Windows;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record DragDestination(Point Point, UIElement? Element)
{
    public static async Task<DragDestination> ReadAsync(string text, CancellationToken cancellationToken)
    {
        if (Offset(text) is { } offset)
            return new DragDestination(offset, null);

        var element = PointerTarget.ElementOf(await ElementSelector.ResolveAsync(text, cancellationToken).ConfigureAwait(false));

        return new DragDestination(await Ui.OnAsync(element, () => PointerTarget.OnScreen(element), cancellationToken).ConfigureAwait(false), element);
    }

    public Vector From(UIElement source) =>
        Element is null ? (Vector)Point : source.PointFromScreen(Point) - PointerTarget.CenterOf(source);

    public IInputElement Receiver(IInputElement source) =>
        Element is { } element && element.CheckAccess() ? PointerTarget.HitOf(element) : source;

    private static Point? Offset(string text) =>
        text.Split(',') is { Length: 2 } parts && Number(parts[0]) is { } x && Number(parts[1]) is { } y ? new Point(x, y) : null;

    private static double? Number(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
}
