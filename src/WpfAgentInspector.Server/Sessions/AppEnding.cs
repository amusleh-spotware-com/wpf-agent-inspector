using System.Diagnostics;

namespace WpfAgentInspector.Server.Sessions;

internal sealed record DetachRequest(bool StopAgent, bool Kill, bool Close)
{
    public string? EndingCall => (Close, Kill) switch
    {
        (true, true) => "detach close=true kill=true",
        (true, false) => "detach close=true",
        (false, true) => "detach kill=true",
        _ => null,
    };
}

internal enum CloseOutcome
{
    NotAsked,
    Closed,
    NoWindow,
    StillOpen,
}

internal static class AppEnding
{
    private static readonly TimeSpan CloseGrace = TimeSpan.FromSeconds(10);

    public static async Task<string> EndAsync(Process process, string label, DetachRequest request, CancellationToken cancellationToken)
    {
        var outcome = request.Close ? await CloseAsync(process, cancellationToken).ConfigureAwait(false) : CloseOutcome.NotAsked;

        if (outcome is CloseOutcome.Closed)
            return "detached and closed " + label + " (exit code " + process.ExitCode.ToString(CultureInfo.InvariantCulture) + ")";

        if (!request.Kill)
            return "detached from " + label + (outcome is CloseOutcome.NoWindow ? " - it has no main window to close" : " - it did not close within 10 s (a prompt may be open)") + "; pass kill=true to end it";

        process.Kill(entireProcessTree: true);

        return "detached and killed " + label;
    }

    private static async Task<CloseOutcome> CloseAsync(Process process, CancellationToken cancellationToken)
    {
        if (!process.CloseMainWindow())
            return process.HasExited ? CloseOutcome.Closed : CloseOutcome.NoWindow;

        try
        {
            await process.WaitForExitAsync(cancellationToken).WaitAsync(CloseGrace, cancellationToken).ConfigureAwait(false);

            return CloseOutcome.Closed;
        }
        catch (TimeoutException)
        {
            return CloseOutcome.StillOpen;
        }
    }
}
