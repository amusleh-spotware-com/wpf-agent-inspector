namespace WpfAgentInspector.Server.Install;

internal sealed record InstallTools(ClaudeCli? Claude, Func<CancellationToken, Task> Settle)
{
    private static readonly TimeSpan SettleDelay = TimeSpan.FromSeconds(1);

    public static InstallTools FromPath(string? path) => new(ClaudeCli.Find(path), static token => Task.Delay(SettleDelay, token));
}

internal sealed record InstallAnswer(string Text, int ExitCode);
