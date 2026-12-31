using System.Windows.Threading;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record RestoredPart(string Name, bool Changed, string? Failure)
{
    public string? LayoutFailure { get; init; }
}

internal sealed record EmulationPart(string Name, Dispatcher Dispatcher, Func<bool> Restore, Func<bool>? Settle = null)
{
    public async Task<RestoredPart> RestoreAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await Ui.RunAsync(Dispatcher, RestoreInOneStep, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            return new RestoredPart(Name, false, Dispatcher.HasShutdownStarted ? null : AgentErrors.From(exception).Message);
        }
    }

    private RestoredPart RestoreInOneStep()
    {
        var changed = Restore();

        return new RestoredPart(Name, changed, null) { LayoutFailure = changed && Settle is { } settle ? FailureOf(settle) : null };
    }

    private static string? FailureOf(Func<bool> settle)
    {
        try
        {
            _ = settle();

            return null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return AgentErrors.From(exception).Message;
        }
    }
}

internal static class EmulationReset
{
    public static async Task<string?> RunAsync(IReadOnlyList<EmulationPart> parts, string consequence, CancellationToken cancellationToken)
    {
        var outcomes = await Task.WhenAll(parts.Select(part => part.RestoreAsync(cancellationToken))).ConfigureAwait(false);

        if (Array.Exists(outcomes, static part => part.Failure is not null))
            throw Incomplete(outcomes, consequence);

        return Array.Exists(outcomes, static part => part.Changed) ? LayoutNotes(outcomes) : null;
    }

    private static string LayoutNotes(RestoredPart[] outcomes) =>
        string.Concat(outcomes.Where(static part => part.LayoutFailure is not null).Select(static part => "\nnote: " + part.Name + " has its original values back, but its layout pass failed: " + part.LayoutFailure));

    private static AgentException Incomplete(RestoredPart[] outcomes, string consequence)
    {
        var failed = outcomes.Where(static part => part.Failure is not null).Select(static part => "\n  not restored: " + part.Name + " - " + part.Failure).ToList();
        var restored = outcomes.Where(static part => part.Changed).Select(static part => "\n  restored: " + part.Name + (part.LayoutFailure is { } layout ? ", but its layout pass failed: " + layout : string.Empty));

        return AgentErrors.Failed(
            failed.Count.ToString(CultureInfo.InvariantCulture) + " emulated part(s) may still be emulated" + consequence + string.Concat(failed.Concat(restored)),
            "close the modal dialog, or fix what blocks that UI thread or throws, then call emulate reset=true again; the original values are kept");
    }
}
