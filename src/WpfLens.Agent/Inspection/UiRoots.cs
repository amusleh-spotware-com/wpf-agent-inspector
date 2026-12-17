using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using WpfLens.Agent.Hosting;

namespace WpfLens.Agent.Inspection;

internal sealed record UiRoot(Visual Visual, IntPtr Handle, bool Visible, Dispatcher Dispatcher)
{
    public bool IsPopup => Visual.GetType().Name is "PopupRoot";
}

internal static class UiRoots
{
    public static async Task<IReadOnlyList<UiRoot>> AllAsync(bool includeHidden, CancellationToken cancellationToken)
    {
        var roots = new List<UiRoot>();

        foreach (var source in Sources())
        {
            if (await RootOfAsync(source, cancellationToken).ConfigureAwait(false) is { } root && (includeHidden || root.Visible))
                roots.Add(root);
        }

        return roots;
    }

    public static async Task<UiRoot> MainAsync(CancellationToken cancellationToken)
    {
        var roots = await AllAsync(includeHidden: false, cancellationToken).ConfigureAwait(false);
        var main = Application.Current is { } application ? await Ui.RunAsync(application.Dispatcher, () => application.MainWindow, cancellationToken).ConfigureAwait(false) : null;

        if (main is not null && roots.FirstOrDefault(root => ReferenceEquals(root.Visual, main)) is { } mainRoot)
            return mainRoot;

        foreach (var root in roots)
        {
            if (root is { Visual: Window, IsPopup: false })
                return root;
        }

        return roots.Count > 0 ? roots[0] : throw AgentErrors.NoWindow();
    }

    private static PresentationSource[] Sources() =>
        [.. PresentationSource.CurrentSources.OfType<PresentationSource>().Where(static source => !source.IsDisposed)];

    private static async Task<UiRoot?> RootOfAsync(PresentationSource source, CancellationToken cancellationToken)
    {
        try
        {
            return await Ui.RunAsync(source.Dispatcher, () => Snapshot(source), cancellationToken).ConfigureAwait(false);
        }
        catch (AgentException)
        {
            return null;
        }
    }

    private static UiRoot? Snapshot(PresentationSource source)
    {
        if (source.IsDisposed || source.RootVisual is not { } visual)
            return null;

        var handle = source is HwndSource hwnd ? hwnd.Handle : IntPtr.Zero;
        var visible = handle == IntPtr.Zero || NativeMethods.IsWindowVisible(handle);

        return new UiRoot(visual, handle, visible, source.Dispatcher);
    }
}
