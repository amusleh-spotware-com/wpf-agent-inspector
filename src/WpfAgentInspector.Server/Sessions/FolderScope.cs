namespace WpfAgentInspector.Server.Sessions;

internal sealed record FolderScope(string Folder, IReadOnlyList<string> Roots)
{
    private static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    private static readonly string[] Shared =
    [
        .. new[]
        {
            Environment.SpecialFolder.Windows,
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86,
            Environment.SpecialFolder.UserProfile,
            Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolder.ApplicationData,
        }.Select(Environment.GetFolderPath).Where(static folder => folder.Length > 0),
    ];

    public static FolderScope Of(string folder)
    {
        if (!Path.IsPathFullyQualified(folder))
            throw Refused("'" + folder + "' is not a full path");

        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

        if (full.StartsWith(@"\\?\", StringComparison.Ordinal) || full.StartsWith(@"\\.\", StringComparison.Ordinal))
            throw Refused(full + " is a device path");

        if (!Directory.Exists(full))
            throw Refused(full + " is not an existing folder");

        var resolved = Resolved(full);

        return IsTooWide(full) || IsTooWide(resolved)
            ? throw Refused(full + " is too wide - it is a drive root, lies in the Windows folder, or holds Windows, Program Files, the user profile or its application data")
            : new FolderScope(full, [.. new[] { full, resolved }.Distinct(StringComparer.OrdinalIgnoreCase)]);
    }

    public bool Contains(string imagePath)
    {
        var full = Path.GetFullPath(imagePath);

        return Roots.Any(root => IsWithin(full, root));
    }

    private static bool IsTooWide(string folder) =>
        Path.GetPathRoot(folder) is not { } root
        || root.Length >= folder.Length
        || IsWithin(folder, Windows)
        || Shared.Any(shared => IsWithin(shared, folder));

    private static bool IsWithin(string path, string root) =>
        path.StartsWith(root, StringComparison.OrdinalIgnoreCase)
        && (path.Length == root.Length || Path.EndsInDirectorySeparator(root) || path[root.Length] == Path.DirectorySeparatorChar);

    private static string Resolved(string folder)
    {
        for (var current = new DirectoryInfo(folder); current is { Parent: not null }; current = current.Parent)
        {
            if (current.ResolveLinkTarget(returnFinalTarget: true) is { } target)
                return Resolved(Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetRelativePath(current.FullName, folder), target.FullName)));
        }

        return folder;
    }

    private static ServerException Refused(string message) =>
        new("InvalidArgument", "folder=: " + message, @"pass the full path of the app's build output or install folder, e.g. folder=C:\src\App\bin\Debug kill=true");
}
