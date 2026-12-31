using System.Runtime.CompilerServices;
using System.Windows;

namespace WpfAgentInspector.Agent.Inspection;

internal static class EmulatedWindows
{
    private static readonly ConditionalWeakTable<Window, WindowEmulation> States = new();
    private static readonly List<WeakReference<Window>> Windows = [];

    public static WindowEmulation StateOf(Window window)
    {
        if (States.TryGetValue(window, out var known))
            return known;

        var created = States.GetValue(window, static opened => new WindowEmulation(opened));

        Windows.Add(new WeakReference<Window>(window));

        return created;
    }

    public static List<WindowEmulation> All()
    {
        Windows.RemoveAll(static reference => !reference.TryGetTarget(out var window) || window.Dispatcher.HasShutdownStarted);

        return [.. Windows.Select(static reference => reference.TryGetTarget(out var window) ? StateOf(window) : null).OfType<WindowEmulation>()];
    }
}
