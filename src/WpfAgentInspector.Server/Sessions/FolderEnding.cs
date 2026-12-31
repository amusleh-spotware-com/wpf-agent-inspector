using System.Diagnostics;
using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.Server.Sessions;

internal static class FolderEnding
{
    private const int Rounds = 3;

    private static readonly TimeSpan ExitGrace = TimeSpan.FromSeconds(10);
    private static readonly EnumerationOptions EveryLevel = new() { RecurseSubdirectories = true, IgnoreInaccessible = true };

    public static async Task<string> EndAsync(SessionRegistry sessions, FolderScope scope, CancellationToken cancellationToken)
    {
        var family = ServerFamily.Ids();
        HashSet<int> seen = [];
        List<string> lines = [];
        var running = RunningImage.All();

        for (var round = 0; round < Rounds && Fresh(running, scope, seen) is { Count: > 0 } fresh; round++)
        {
            lines.AddRange(await Task.WhenAll(fresh.Select(image => EndOneAsync(sessions, image, family, cancellationToken))).ConfigureAwait(false));
            running = RunningImage.All();
        }

        lines.AddRange(StillRunning(running, scope, seen));

        return Report(scope, lines, Unreadable(scope, [.. running.Where(image => !seen.Contains(image.ProcessId))]));
    }

    internal static async Task<string> EndOneAsync(SessionRegistry sessions, RunningImage image, HashSet<int> family, CancellationToken cancellationToken)
    {
        if (family.Contains(image.ProcessId))
            return "skipped " + image.Label + ": it is this WpfAgentInspector server or one of its parent processes";

        if (ProcessImage.PathOf(image.ProcessId) != image.ImagePath || !Process.TryGetProcessById(image.ProcessId, out var process))
            return "ended " + image.Label;

        using (process)
        {
            sessions.Watched.Sent(image.ProcessId, "detach folder= kill=true");

            var failure = await KillAsync(process, cancellationToken).ConfigureAwait(false);

            await sessions.ForgetAsync(image.ProcessId).ConfigureAwait(false);

            return failure is null ? "ended " + image.Label : "could not end " + image.Label + ": " + failure;
        }
    }

    private static async Task<string?> KillAsync(Process process, CancellationToken cancellationToken)
    {
        try
        {
            process.Kill();
            await process.WaitForExitAsync(cancellationToken).WaitAsync(ExitGrace, cancellationToken).ConfigureAwait(false);

            return null;
        }
        catch (TimeoutException)
        {
            return "it still runs 10 s after it was killed";
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return exception.Message;
        }
    }

    private static List<RunningImage> Fresh(List<RunningImage> running, FolderScope scope, HashSet<int> seen) =>
        [.. running.Where(image => image.ImagePath is { Length: > 0 } path && scope.Contains(path) && seen.Add(image.ProcessId))];

    internal static IEnumerable<string> StillRunning(List<RunningImage> running, FolderScope scope, HashSet<int> seen) =>
        Fresh(running, scope, seen).Select(static image => "still running " + image.Label + ": something starts it again after every kill");

    private static List<RunningImage> Unreadable(FolderScope scope, List<RunningImage> running)
    {
        var names = Directory.EnumerateFiles(scope.Folder, "*.exe", EveryLevel).Select(static file => Path.GetFileNameWithoutExtension(file)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return [.. running.Where(image => image.ImagePath is null && names.Contains(image.Name))];
    }

    internal static string Report(FolderScope scope, List<string> lines, List<RunningImage> unreadable)
    {
        if (lines.Count is 0)
            lines.Add("no process runs from " + scope.Folder);

        if (unreadable.Count > 0)
            lines.Add("not checked, access denied: " + string.Join(", ", unreadable.Select(static image => image.Label)) + " - named like an exe in that folder; end it from an elevated shell");

        return string.Join('\n', lines);
    }
}
