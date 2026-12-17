using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.Agent.Commands;

internal static class SessionCommands
{
    private static readonly TimeSpan StopDelay = TimeSpan.FromMilliseconds(200);

    public static void Register(CommandRouter router)
    {
        router.Add("hello", HelloAsync);
        router.Add("shutdown", ShutdownAsync);
        router.Add("ready", ReadyAsync);
    }

    private static async Task<CommandResult> ReadyAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var roots = await UiRoots.AllAsync(includeHidden: false, cancellationToken).ConfigureAwait(false);

        return CommandResult.Of("ready roots=" + roots.Count.ToString(CultureInfo.InvariantCulture));
    }

    private static async Task<CommandResult> HelloAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        await FaultHooks.SlowHelloAsync(AgentRuntime.StartedUtc, cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(Texts.Invariant($"agent={AgentRuntime.Version} protocol={ProtocolInfo.Version} pid={AgentRuntime.ProcessId} process={RuntimeFacts.ProcessName} runtime={RuntimeFacts.Runtime} mode={AgentRuntime.Mode}"));
    }

    private static Task<CommandResult> ShutdownAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        _ = Task.Run(static async () =>
        {
            await Task.Delay(StopDelay).ConfigureAwait(false);
            AgentRuntime.Stop();
        }, CancellationToken.None);

        return CommandResult.Done("agent stopped listening in pid " + AgentRuntime.ProcessId.ToString(CultureInfo.InvariantCulture) + " - the app keeps running; attach again to restart it");
    }
}
