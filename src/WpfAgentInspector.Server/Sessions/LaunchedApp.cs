using System.Diagnostics;

namespace WpfAgentInspector.Server.Sessions;

internal sealed record LaunchedApp(Process Process, string Mode, LaunchOutput Output, string? ImagePath, DateTime StartedAt)
{
    private static readonly TimeSpan ExitGrace = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ExitPoll = TimeSpan.FromMilliseconds(100);

    public async Task<bool> HasExitedAsync()
    {
        var deadline = DateTime.UtcNow + ExitGrace;

        while (!Process.HasExited)
        {
            if (DateTime.UtcNow >= deadline)
                return false;

            await Task.Delay(ExitPoll).ConfigureAwait(false);
        }

        return true;
    }
}

internal sealed class LaunchOutput
{
    private const int Capacity = 20;

    private readonly Lock gate = new();
    private readonly Queue<string> lines = new(Capacity);

    public void Add(string? line)
    {
        if (line is not { Length: > 0 })
            return;

        lock (gate)
        {
            if (lines.Count == Capacity)
                lines.Dequeue();

            lines.Enqueue(line);
        }
    }

    public string Tail()
    {
        lock (gate)
            return string.Join("\n", lines);
    }
}
