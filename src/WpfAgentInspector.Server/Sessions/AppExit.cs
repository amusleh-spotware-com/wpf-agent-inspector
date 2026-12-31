using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.Server.Sessions;

internal sealed record AppExit(string App, ProcessEnd End, DateTimeOffset AttachedAt, SentCall? LastCall, string Output)
{
    public string Describe(string? unanswered) =>
        App + " exited" + Code + Elapsed + (unanswered is null ? CallBefore : ", before it answered " + unanswered) + LastOutput;

    private string Code => End.ExitCode is { } code
        ? " with exit code " + code.ToString(CultureInfo.InvariantCulture)
        : " (its exit code could not be read)";

    private string Elapsed => End.At - AttachedAt is { Ticks: >= 0 } elapsed
        ? ", " + Seconds(elapsed) + " after the attach"
        : string.Empty;

    private string CallBefore => LastCall is { } call && End.At - call.At is { Ticks: >= 0 } earlier
        ? "; this server's last call before it: " + call.Text + ", " + Seconds(earlier) + " earlier"
        : string.Empty;

    private string LastOutput => Output.Length is 0 ? string.Empty : "; the app's last output:\n" + Output;

    private static string Seconds(TimeSpan time) => time.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s";
}
