using System.Security.Cryptography;

namespace WpfAgentInspector.Server.Sessions;

internal sealed record AgentFiles(string SourceRoot, string CacheRoot)
{
    public const string AgentAssembly = "WpfAgentInspector.Agent.dll";
    public const string BootAssembly = "WpfAgentInspector.Boot.dll";

    public static AgentFiles Default() => new(AppContext.BaseDirectory, DefaultCache());

    public static string DefaultCache() =>
        Environment.GetEnvironmentVariable("WPF_AGENT_INSPECTOR_CACHE") is { Length: > 0 } overridden
            ? overridden
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WpfAgentInspector");

    public static string FrameworkFor(TargetProcess target) => target.Runtime switch
    {
        RuntimeKind.Framework => "net462",
        RuntimeKind.Core => FrameworkForCore(target.RuntimeVersion),
        _ => throw ServerErrors.AttachFailed("pid " + target.ProcessId.ToString(CultureInfo.InvariantCulture) + " runs neither the .NET Framework CLR nor CoreCLR", "WpfAgentInspector attaches to WPF apps on .NET Framework 4.6.2+ or .NET 8+"),
    };

    public static string FrameworkForCore(string version) =>
        int.TryParse(version.AsSpan(0, Math.Max(0, version.IndexOf('.'))), NumberStyles.None, CultureInfo.InvariantCulture, out var major) switch
        {
            true when major >= 11 => "net11.0-windows",
            true when major >= 8 => "net8.0-windows",
            _ => throw ServerErrors.AttachFailed(".NET " + version + " is older than .NET 8", "retarget the app to .NET 8 or later"),
        };

    public string SourceAgent(string framework) => Path.Combine(SourceRoot, "agent", framework, AgentAssembly);

    public string SourceBoot(string rid) => Path.Combine(SourceRoot, "boot", rid, BootAssembly);

    public Task<string> AgentAsync(string framework, CancellationToken cancellationToken) =>
        StageAsync(SourceAgent(framework), Path.Combine("agent", framework), AgentAssembly, cancellationToken);

    public Task<string> BootAsync(string rid, CancellationToken cancellationToken) =>
        StageAsync(SourceBoot(rid), Path.Combine("boot", rid), BootAssembly, cancellationToken);

    public string LogPath() => Path.Combine(CacheRoot, "logs", "boot.log");

    private async Task<string> StageAsync(string source, string kind, string fileName, CancellationToken cancellationToken)
    {
        if (!File.Exists(source))
            throw ServerErrors.AttachFailed("the packaged " + fileName + " is missing at " + source, "reinstall the tool: dotnet tool update -g WpfAgentInspector");

        var bytes = await File.ReadAllBytesAsync(source, cancellationToken).ConfigureAwait(false);
        var directory = Path.Combine(CacheRoot, kind, Convert.ToHexString(SHA256.HashData(bytes).AsSpan(0, 8)));
        var target = Path.Combine(directory, fileName);

        if (File.Exists(target))
            return target;

        Directory.CreateDirectory(directory);

        var staging = target + "." + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + ".tmp";

        await File.WriteAllBytesAsync(staging, bytes, cancellationToken).ConfigureAwait(false);
        File.Move(staging, target, overwrite: true);

        return target;
    }
}
