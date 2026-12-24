using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal static class PropertyWatches
{
#if NET9_0_OR_GREATER
    private static readonly Lock Gate = new();
#else
    private static readonly object Gate = new();
#endif
    private static readonly List<PropertyWatch> Active = [];

    public static PropertyWatch Start(object element, string path)
    {
        Stop(Handles.Label(element), path);

        var watch = PropertyWatch.Start(element, path);

        lock (Gate)
        {
            if (Active.Count is 0)
                WatchLog.RestartClock();

            Active.Add(watch);
        }

        return watch;
    }

    public static int Stop(string? element, string? path)
    {
        var stopping = Matching(element, path);

        foreach (var watch in stopping)
            Drop(watch);

        return stopping.Count;
    }

    public static void Drop(PropertyWatch watch)
    {
        lock (Gate)
            Active.Remove(watch);

        watch.Stop();
    }

    public static List<PropertyWatch> Matching(string? element, string? path)
    {
        lock (Gate)
            return [.. Active.Where(watch => (element is null || watch.Element == element) && (path is null || watch.Path == path))];
    }
}
