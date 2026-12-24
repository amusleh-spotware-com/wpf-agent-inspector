using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class RootReader
{
    public const int Limit = 3000;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    public static async Task<UiCapture> ReadAsync(PresentationSource? first, int limit, UiCapture? earlier, CancellationToken cancellationToken)
    {
        var roots = new List<RootCapture>();
        var skipped = 0;
        var left = limit;

        foreach (var source in Sources(first))
        {
            var read = await TryReadAsync(source, Math.Max(1, left), earlier, cancellationToken).ConfigureAwait(false);

            skipped += read.Skipped ? 1 : 0;

            if (read.Root is not { } root)
                continue;

            roots.Add(root);
            left -= root.Nodes.Count;
        }

        return new UiCapture(roots, skipped);
    }

    private static PresentationSource[] Sources(PresentationSource? first) =>
        [.. PresentationSource.CurrentSources.OfType<PresentationSource>().Where(static source => !source.IsDisposed).OrderByDescending(source => ReferenceEquals(source, first))];

    private static async Task<RootRead> TryReadAsync(PresentationSource source, int limit, UiCapture? earlier, CancellationToken cancellationToken)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        Diagnostics.ExceptionLog.Watch(source.Dispatcher);
        patience.CancelAfter(Patience);

        try
        {
            return new RootRead(await Ui.RunAsync(source.Dispatcher, () => Read(source, limit, earlier), patience.Token).ConfigureAwait(false), false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            return new RootRead(null, source.Dispatcher is { HasShutdownStarted: false });
        }
    }

    private static RootCapture? Read(PresentationSource source, int limit, UiCapture? earlier)
    {
        if (source.IsDisposed || source.RootVisual is not { } root || !IsShown(source, root))
            return null;

        var nodes = new List<ElementState>();
        var whole = Walk(root, nodes, earlier?.Find(root) is { Cut: true } ? 1 : limit);

        return new RootCapture(root, nodes, !whole);
    }

    private static bool Walk(Visual root, List<ElementState> nodes, int limit)
    {
        var pending = new Stack<DependencyObject>();

        for (DependencyObject? node = root; node is not null; node = pending.Count > 0 ? pending.Pop() : null)
        {
            if (IsFocusMark(node))
                continue;

            if (ReferenceEquals(node, root) || !Describe.IsTemplatePart(node))
            {
                if (nodes.Count >= limit)
                    return false;

                nodes.Add(ElementState.Of(node));
            }

            for (var index = VisualTreeHelper.GetChildrenCount(node) - 1; index >= 0; index--)
                pending.Push(VisualTreeHelper.GetChild(node, index));
        }

        return true;
    }

    private static bool IsFocusMark(DependencyObject node) =>
        node is Adorner && node.GetType().Name is "CaretElement" or "FocusVisualAdorner";

    private static bool IsShown(PresentationSource source, Visual root) =>
        (source is not HwndSource window || NativeMethods.IsWindowVisible(window.Handle)) && !IsClosingPopup(root);

    private static bool IsClosingPopup(Visual root)
    {
        if (root.GetType().Name is not "PopupRoot")
            return false;

        for (DependencyObject? node = root; node is not null; node = VisualTreeHelper.GetChildrenCount(node) > 0 ? VisualTreeHelper.GetChild(node, 0) : null)
        {
            if (LogicalTreeHelper.GetParent(node) is Popup popup)
                return !popup.IsOpen;
        }

        return false;
    }

    private sealed record RootRead(RootCapture? Root, bool Skipped);
}
