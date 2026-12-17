namespace WpfAgentInspector.Server.Sessions;

internal static class RuntimeConfig
{
    public static async Task<string> WriteAsync(string cacheRoot, string version, CancellationToken cancellationToken)
    {
        var directory = Path.Combine(cacheRoot, "runtimeconfig");
        var path = Path.Combine(directory, "wpf-agent-inspector-" + version + ".runtimeconfig.json");

        if (File.Exists(path))
            return path;

        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(path, Render(version), cancellationToken).ConfigureAwait(false);

        return path;
    }

    public static string Render(string version) =>
        $$"""
        {
          "runtimeOptions": {
            "tfm": "net{{Major(version)}}.0",
            "framework": { "name": "Microsoft.NETCore.App", "version": "{{version}}" }
          }
        }
        """;

    private static string Major(string version) => version.IndexOf('.') is var dot and > 0 ? version[..dot] : version;
}
