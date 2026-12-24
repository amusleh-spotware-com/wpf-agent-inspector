namespace WpfAgentInspector.Agent.Diagnostics;

internal static class WatchedPath
{
    public const string Context = "DataContext";

    public static IEnumerable<string> Owners(string path)
    {
        var segments = path.Split('.');

        return Enumerable.Range(1, segments.Length - 1).Select(length => string.Join(".", segments.Take(length))).Where(static owner => owner is not Context);
    }
}
