using System.Diagnostics;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class WaitCommands
{
    private const int LongestTimeoutMs = 300_000;

    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    public static void Register(CommandRouter router) => router.Add("wait_for", WaitAsync);

    private static async Task<CommandResult> WaitAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var selector = arguments.Required("element");
        var condition = new ElementCondition(arguments.Text("property"), arguments.Text("equals"), arguments.Flag("gone"));
        var timeout = TimeSpan.FromMilliseconds(arguments.Integer("timeoutMs", 5000, 0, LongestTimeoutMs));
        var clock = Stopwatch.StartNew();

        while (true)
        {
            if (await ProbeAsync(selector, condition, cancellationToken).ConfigureAwait(false) is { } satisfied)
                return CommandResult.Of("satisfied after " + clock.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms: " + satisfied);

            if (clock.Elapsed >= timeout)
                throw AgentErrors.Failed("timed out after " + clock.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms waiting for " + condition.Describe(selector) + " - last state: " + await LastStateAsync(selector, condition, cancellationToken).ConfigureAwait(false), "raise timeoutMs= (max 300000), or check the selector with find_elements");

            await Task.Delay(Interval, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<string?> ProbeAsync(string selector, ElementCondition condition, CancellationToken cancellationToken)
    {
        var element = await FindAsync(selector, cancellationToken).ConfigureAwait(false);

        if (condition.Gone)
            return element is null ? selector + " is gone" : null;

        if (element is null)
            return null;

        return await Ui.OnAsync(element, () => condition.Check(element), cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<object?> FindAsync(string selector, CancellationToken cancellationToken)
    {
        try
        {
            return await ElementSelector.TryResolveAsync(selector, cancellationToken).ConfigureAwait(false);
        }
        catch (AgentException exception) when (exception.Code is "ElementGone")
        {
            return null;
        }
    }

    private static async Task<string> LastStateAsync(string selector, ElementCondition condition, CancellationToken cancellationToken)
    {
        var element = await FindAsync(selector, cancellationToken).ConfigureAwait(false);

        return element is null ? "not found" : await Ui.OnAsync(element, () => condition.Current(element), cancellationToken).ConfigureAwait(false);
    }
}
