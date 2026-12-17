using System.Runtime.InteropServices;

namespace WpfAgentInspector.Server.Remote;

internal static class GuestBundle
{
    public const string Script = "guest.cmd";

    private const string Dotnet = "dotnet";
    public const string ScriptText = "@echo off\r\n\"%~dp0dotnet\\dotnet.exe\" \"%~dp0tool\\wpf-agent-inspector.dll\" guest %*\r\n";

    public static async Task<string> CreateAsync(string output, CancellationToken cancellationToken)
    {
        var root = Path.GetFullPath(output);
        var runtime = RuntimeEnvironment.GetRuntimeDirectory().TrimEnd(Path.DirectorySeparatorChar);

        if ((root + Path.DirectorySeparatorChar).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new ServerException("InvalidArgument", "--out " + root + " is inside the tool's own folder, which the bundle copies", "pass a folder outside " + AppContext.BaseDirectory);

        Copy(AppContext.BaseDirectory, Path.Combine(root, "tool"));
        CopyRuntime(runtime, Path.Combine(root, Dotnet));
        await File.WriteAllTextAsync(Path.Combine(root, Script), ScriptText, cancellationToken).ConfigureAwait(false);

        return "bundled wpf-agent-inspector with its own .NET " + Path.GetFileName(runtime) + " runtime in " + root + " (" + Megabytes(root) + " MB)\nnext: copy the folder into the VM and run " + Script + " there - nothing needs installing in the VM";
    }

    private static void Copy(string source, string target)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));

            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: true);
        }
    }

    private static string Megabytes(string root) =>
        (Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Sum(static file => new FileInfo(file).Length) / (1024 * 1024)).ToString(CultureInfo.InvariantCulture);

    private static void CopyRuntime(string runtime, string target)
    {
        var version = Path.GetFileName(runtime);
        var web = Path.GetDirectoryName(typeof(Microsoft.AspNetCore.Builder.WebApplication).Assembly.Location)!;
        var installed = Directory.GetParent(runtime)?.Parent?.Parent?.FullName is { } root && File.Exists(Path.Combine(root, Dotnet + ".exe"))
            ? root
            : throw new ServerException("Unsupported", "this copy of wpf-agent-inspector does not run on a shared .NET install, so there is no runtime to bundle", "install it as a .NET tool (dotnet tool install -g WpfAgentInspector) and run bundle from there");

        Copy(Path.Combine(installed, "host", "fxr", version), Path.Combine(target, "host", "fxr", version));
        Copy(runtime, Path.Combine(target, "shared", "Microsoft.NETCore.App", version));
        Copy(web, Path.Combine(target, "shared", "Microsoft.AspNetCore.App", Path.GetFileName(web)));
        File.Copy(Path.Combine(installed, Dotnet + ".exe"), Path.Combine(target, Dotnet + ".exe"), overwrite: true);
    }
}
