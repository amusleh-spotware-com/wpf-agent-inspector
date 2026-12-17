using System.Diagnostics;

namespace WpfAgentInspector.Server.Sessions;

internal sealed record LaunchedApp(Process Process, string Mode, LaunchOutput Output)
{
    private static readonly TimeSpan ExitGrace = TimeSpan.FromSeconds(2);

    public async Task<bool> HasExitedAsync()
    {
        try
        {
            await Process.WaitForExitAsync().WaitAsync(ExitGrace).ConfigureAwait(false);

            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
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
