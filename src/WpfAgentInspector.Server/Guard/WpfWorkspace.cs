namespace WpfAgentInspector.Server.Guard;

internal static class WpfWorkspace
{
    private const int UpwardLimit = 8;
    private const int ProjectLimit = 400;
    private static readonly string[] Skipped = ["bin", "obj", ".git", ".vs", "node_modules", "artifacts", "TestResults"];

    public static async Task<bool> ContainsWpfAsync(string directory, CancellationToken cancellationToken)
    {
        if (AgentPipes.Any())
            return true;

        var root = Root(directory);

        foreach (var project in Projects(root).Take(ProjectLimit))
        {
            if (await DeclaresWpfAsync(project, cancellationToken).ConfigureAwait(false))
                return true;
        }

        return false;
    }

    public static string Root(string directory)
    {
        var current = new DirectoryInfo(directory);

        for (var level = 0; current is not null && level < UpwardLimit; level++, current = current.Parent)
        {
            if (current.EnumerateFiles("*.sln*").Any() || Directory.Exists(Path.Combine(current.FullName, ".git")))
                return current.FullName;
        }

        return directory;
    }

    private static IEnumerable<string> Projects(string root)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 5, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };

        return Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*.*proj", options).Concat(Directory.EnumerateFiles(root, "Directory.Build.props", options)).Where(static path => !InSkipped(path))
            : [];
    }

    private static bool InSkipped(string path)
    {
        foreach (var range in path.AsSpan().SplitAny("\\/"))
        {
            foreach (var skipped in Skipped)
            {
                if (path.AsSpan()[range].Equals(skipped, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
    }

    private static async Task<bool> DeclaresWpfAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var text = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);

            return text.Contains("<UseWPF>true</UseWPF>", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}

internal static class AgentPipes
{
    public static bool Any()
    {
        try
        {
            return Directory.EnumerateFiles(@"\\.\pipe\").Any(static pipe => pipe.Contains("wpf-agent-inspector-", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
