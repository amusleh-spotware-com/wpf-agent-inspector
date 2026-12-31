using System.Windows;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed record WatchStart(string Watching, string Notes)
{
    private const string NotLoaded = "\nnote: the element is not loaded now, so this watch may not end by itself - action=stop ends it";
    private const string NeverUnloaded = "\nnote: this target has no Unloaded event, so this watch does not end by itself - action=stop ends it";
    private const string Indexed = "\nnote: [index] follows the item that is there now, not a later one in its place";

    public static WatchStart Begin(object target, string path) =>
        new(PropertyWatches.Start(target, path).Render(), EndNote(target) + (path.Any(static letter => letter is '[') ? Indexed : string.Empty));

    private static string EndNote(object target) => target switch
    {
        FrameworkElement { IsLoaded: true } or FrameworkContentElement { IsLoaded: true } => string.Empty,
        FrameworkElement or FrameworkContentElement => NotLoaded,
        _ => NeverUnloaded,
    };
}
