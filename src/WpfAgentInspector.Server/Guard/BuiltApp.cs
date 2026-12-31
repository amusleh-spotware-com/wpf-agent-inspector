using System.Text.RegularExpressions;

namespace WpfAgentInspector.Server.Guard;

internal static partial class BuiltApp
{
    private const int UpwardLimit = 8;
    private static readonly EnumerationOptions Deep = new() { RecurseSubdirectories = true, MaxRecursionDepth = 5, IgnoreInaccessible = true };

    public static async Task<string?> FindAsync(string view, CancellationToken cancellationToken)
    {
        if (!File.Exists(view) || ProjectOf(view) is not { Directory: { } folder } project)
            return null;

        var name = await NameAsync(project, cancellationToken).ConfigureAwait(false);
        var newest = Outputs(folder, name).MaxBy(Written);

        return newest is not null && Written(newest) >= File.GetLastWriteTimeUtc(view) ? newest.FullName : null;
    }

    private static IEnumerable<FileInfo> Outputs(DirectoryInfo project, string name) =>
        new DirectoryInfo(Path.Combine(project.FullName, "bin")) is { Exists: true } bin ? bin.EnumerateFiles(name + ".exe", Deep) : [];

    private static FileInfo? ProjectOf(string view)
    {
        var folder = Directory.GetParent(view);

        for (var level = 0; folder is not null && level < UpwardLimit; level++, folder = folder.Parent)
        {
            if (folder.EnumerateFiles("*.*proj").Take(2).ToArray() is [var first, .. var others])
                return others is [] ? first : null;
        }

        return null;
    }

    private static async Task<string> NameAsync(FileInfo project, CancellationToken cancellationToken)
    {
        var text = await File.ReadAllTextAsync(project.FullName, cancellationToken).ConfigureAwait(false);

        return AssemblyName().Match(text) is { Success: true } named ? named.Groups["name"].Value : Path.GetFileNameWithoutExtension(project.Name);
    }

    private static DateTime Written(FileInfo app)
    {
        var library = File.GetLastWriteTimeUtc(Path.ChangeExtension(app.FullName, ".dll"));

        return library > app.LastWriteTimeUtc ? library : app.LastWriteTimeUtc;
    }

    [GeneratedRegex(@"<AssemblyName>\s*(?<name>[^<]+?)\s*</AssemblyName>", RegexOptions.CultureInvariant)]
    private static partial Regex AssemblyName();
}
