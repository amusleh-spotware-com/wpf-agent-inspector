using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.Server.Tools;

internal static class VanishedApp
{
    private const int ExitPolls = 20;

    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);

    public static async Task<ServerException> LostAsync(SessionRegistry sessions, int processId, string unanswered, CancellationToken cancellationToken)
    {
        for (var poll = 0; poll < ExitPolls && ProcessCatalog.IsAlive(processId); poll++)
            await Task.Delay(Poll, cancellationToken).ConfigureAwait(false);

        return ProcessCatalog.IsAlive(processId) ? ServerErrors.AgentLost(processId) : await sessions.Watched.LostAsync(processId, unanswered, cancellationToken).ConfigureAwait(false);
    }
}
