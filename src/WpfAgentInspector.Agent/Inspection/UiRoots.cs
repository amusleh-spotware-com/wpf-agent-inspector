using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record UiRoot(Visual Visual, IntPtr Handle, bool Visible, Dispatcher Dispatcher)
{
    public bool IsPopup => Visual.GetType().Name is "PopupRoot";
}

internal sealed record RootScan(IReadOnlyList<UiRoot> Roots, int Busy)
{
    public string Note => Busy is 0 ? string.Empty : "\n" + Busy.ToString(CultureInfo.InvariantCulture) + " root(s) skipped: their UI thread did not answer within 10 s";
}

internal static class UiRoots
{
    public static async Task<IReadOnlyList<UiRoot>> AllAsync(bool includeHidden, CancellationToken cancellationToken)
    {
        var scan = await ScanAsync(includeHidden, cancellationToken).ConfigureAwait(false);

        return scan.Busy > 0 ? throw AgentErrors.UiBusy() : scan.Roots;
    }

    public static async Task<RootScan> ScanAsync(bool includeHidden, CancellationToken cancellationToken)
    {
        var outcomes = await Task.WhenAll(Sources().Select(source => RootOfAsync(source, cancellationToken))).ConfigureAwait(false);
        var roots = outcomes.Select(static outcome => outcome.Root).OfType<UiRoot>().Where(root => includeHidden || root.Visible).ToList();

        return new RootScan(roots, outcomes.Count(static outcome => outcome.Busy));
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

    private static async Task<RootOutcome> RootOfAsync(PresentationSource source, CancellationToken cancellationToken)
    {
        Diagnostics.ExceptionLog.Watch(source.Dispatcher);

        try
        {
            return new RootOutcome(await Ui.RunAsync(source.Dispatcher, () => Snapshot(source), cancellationToken).ConfigureAwait(false), false);
        }
        catch (TimeoutException)
        {
            return new RootOutcome(null, true);
        }
        catch (AgentException exception) when (exception.Code is "UiThreadBusy")
        {
            return new RootOutcome(null, true);
        }
        catch (AgentException)
        {
            return new RootOutcome(null, false);
        }
    }

    private sealed record RootOutcome(UiRoot? Root, bool Busy);

    private static UiRoot? Snapshot(PresentationSource source)
    {
        if (source.IsDisposed || source.RootVisual is not { } visual)
            return null;

        var handle = source is HwndSource hwnd ? hwnd.Handle : IntPtr.Zero;
        var visible = handle == IntPtr.Zero || NativeMethods.IsWindowVisible(handle);

        return new UiRoot(visual, handle, visible, source.Dispatcher);
    }
}
