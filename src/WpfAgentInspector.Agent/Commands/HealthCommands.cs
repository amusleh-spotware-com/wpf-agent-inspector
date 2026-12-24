using WpfAgentInspector.Agent.Diagnostics;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Commands;

internal static class HealthCommands
{
    public static void Register(CommandRouter router) => router.Add("ui_health", HealthAsync);

    private static async Task<CommandResult> HealthAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var seconds = arguments.Integer("seconds", 2, 1, 10);
        var dispatchers = ThreadHealth.Dispatchers();

        if (dispatchers.Count is 0)
            throw AgentErrors.NoWindow();

        var before = Collections.Now();
        var threads = await Task.WhenAll(dispatchers.Select(dispatcher => ThreadHealth.MeasureAsync(dispatcher, TimeSpan.FromSeconds(seconds), cancellationToken))).ConfigureAwait(false);
        var process = ProcessHealth.Take(before);
        var header = "sampled " + seconds.ToString(CultureInfo.InvariantCulture) + " s";

        return CommandResult.Of(string.Join("\n", [header, .. threads.Select(static thread => thread.Render()), process.Render(), HealthVerdict.Of(threads, process, seconds)]));
    }
}
