using WpfAgentInspector.Server.Updates;

namespace WpfAgentInspector.Server.Guard;

internal sealed record SessionMemory(string Folder, TimeProvider Clock)
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Kept = TimeSpan.FromDays(7);

    public bool ScriptNoted => File.Exists(Scripted);

    private string Edited => Path.Combine(Folder, "edited");

    private string Reminded => Path.Combine(Folder, "reminded");

    private string Scripted => Path.Combine(Folder, "scripted");

    public static SessionMemory Named(string sessionId, string? root = null) =>
        new(Path.Combine(root ?? Path.Combine(UpdateSettings.Home(), ".wpf-agent-inspector", "hooks"), Safe(sessionId) is { Length: > 0 } name ? name : "default"), TimeProvider.System);

    public async Task RememberAsync(string view, CancellationToken cancellationToken)
    {
        Prepare();
        await File.WriteAllTextAsync(Edited, view, cancellationToken).ConfigureAwait(false);
    }

    public async Task<string?> PendingAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(Edited) || Age(File.GetLastWriteTimeUtc(Reminded)) < Quiet)
            return null;

        var view = await File.ReadAllTextAsync(Edited, cancellationToken).ConfigureAwait(false);

        return HookPayload.IsUi(view) ? view : null;
    }

    public void Claim()
    {
        File.Move(Edited, Reminded, overwrite: true);
        File.SetLastWriteTimeUtc(Reminded, Clock.GetUtcNow().UtcDateTime);
    }

    public void Forget()
    {
        if (File.Exists(Edited))
            File.Delete(Edited);
    }

    public async Task NoteScriptAsync(CancellationToken cancellationToken)
    {
        Prepare();
        await File.WriteAllTextAsync(Scripted, string.Empty, cancellationToken).ConfigureAwait(false);
    }

    public TimeSpan Age(DateTime writtenUtc) => Clock.GetUtcNow().UtcDateTime - writtenUtc;

    private void Prepare()
    {
        if (Directory.Exists(Folder))
            return;

        if (Directory.GetParent(Folder) is { Exists: true } root)
            Sweep(root);

        Directory.CreateDirectory(Folder);
    }

    private void Sweep(DirectoryInfo root)
    {
        try
        {
            foreach (var session in root.EnumerateDirectories().Where(session => Age(session.LastWriteTimeUtc) > Kept))
                session.Delete(recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static string Safe(string text) => string.Concat(text.Where(static character => char.IsAsciiLetterOrDigit(character) || character is '-'));
}
