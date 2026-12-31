using System.Windows.Threading;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record RestoredPart(string Name, bool Changed, string? Failure);

internal sealed record EmulationPart(string Name, Dispatcher Dispatcher, Func<bool> Restore)
{
    public async Task<RestoredPart> RestoreAsync(CancellationToken cancellationToken)
    {
        try
        {
            return new RestoredPart(Name, await Ui.RunAsync(Dispatcher, Restore, cancellationToken).ConfigureAwait(false), null);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            return new RestoredPart(Name, false, Dispatcher.HasShutdownStarted ? null : AgentErrors.From(exception).Message);
        }
    }
}

internal static class EmulationReset
{
    public static async Task<bool> RunAsync(IReadOnlyList<EmulationPart> parts, string consequence, CancellationToken cancellationToken)
    {
        var outcomes = await Task.WhenAll(parts.Select(part => part.RestoreAsync(cancellationToken))).ConfigureAwait(false);

        return Array.Exists(outcomes, static part => part.Failure is not null)
            ? throw Incomplete(outcomes, consequence)
            : Array.Exists(outcomes, static part => part.Changed);
    }

    private static AgentException Incomplete(RestoredPart[] outcomes, string consequence)
    {
        var failed = outcomes.Where(static part => part.Failure is not null).Select(static part => "\n  not restored: " + part.Name + " - " + part.Failure).ToList();
        var restored = outcomes.Where(static part => part.Changed).Select(static part => "\n  restored: " + part.Name);

        return AgentErrors.Failed(
            failed.Count.ToString(CultureInfo.InvariantCulture) + " emulated part(s) may still be emulated" + consequence + string.Concat(failed.Concat(restored)),
            "close the modal dialog, or fix what blocks that UI thread or throws, then call emulate reset=true again; the original values are kept");
    }
}
