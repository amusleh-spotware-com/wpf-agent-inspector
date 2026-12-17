namespace WpfLens.E2ETests;

internal static class Repository
{
    public static string Root { get; } = FindRoot();

    public static string Configuration { get; } = new DirectoryInfo(AppContext.BaseDirectory).Parent?.Name ?? "Debug";

    public static string Server { get; } = Existing(Path.Combine(Root, "src", "WpfLens.Server", "bin", Configuration, "net11.0", "wpflens.dll"), "build WpfLens.Server first");

    public static string Sample(string runtime) =>
        Existing(Path.Combine(Root, "samples", "WpfLens.Sample." + runtime, "bin", Configuration, Framework(runtime), "WpfLens.Sample." + runtime + ".exe"), "build the sample apps first");

    public static string IsolatedDirectory(string purpose) => Directory.CreateTempSubdirectory("wpflens-e2e-" + purpose + "-").FullName;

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

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WpfLens.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("WpfLens.slnx not found above the test binaries");
    }
}
