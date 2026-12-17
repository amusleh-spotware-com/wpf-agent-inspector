namespace WpfAgentInspector.E2ETests;

internal static class Repository
{
    public static string Root { get; } = FindRoot();

    public static string Configuration { get; } = new DirectoryInfo(AppContext.BaseDirectory).Parent?.Name ?? "Debug";

    public static string Server { get; } = Existing(Path.Combine(Root, "src", "WpfAgentInspector.Server", "bin", Configuration, "net11.0", "wpf-agent-inspector.dll"), "build WpfAgentInspector.Server first");

    public static string Sample(string runtime) =>
        Existing(Path.Combine(Root, "samples", "WpfAgentInspector.Sample." + runtime, "bin", Configuration, Framework(runtime), "WpfAgentInspector.Sample." + runtime + ".exe"), "build the sample apps first");

    public static string IsolatedDirectory(string purpose) => Directory.CreateTempSubdirectory("wpf-agent-inspector-e2e-" + purpose + "-").FullName;

    private static string Framework(string runtime) => runtime switch
    {
        "Net11" => "net11.0-windows",
        "Net10" => "net10.0-windows",
        _ => "net48",
    };

    private static string Existing(string path, string remedy) => File.Exists(path) ? path : throw new FileNotFoundException(remedy, path);

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WpfAgentInspector.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("WpfAgentInspector.slnx not found above the test binaries");
    }
}
