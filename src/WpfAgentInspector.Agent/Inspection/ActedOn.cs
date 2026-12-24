using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record ActedOn(object Element, string? State)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    public static async Task<ActedOn> ReadAsync(object element, CancellationToken cancellationToken) =>
        new(element, await StateAsync(element, cancellationToken).ConfigureAwait(false));

    public string? ChangeTo(ActedOn after) =>
        State is null || after.State is null || State == after.State ? null : "state: " + Shown(State) + " -> " + Shown(after.State);

    private static string Shown(string state) => state.Length > 0 ? state : "none";

    private static async Task<string?> StateAsync(object element, CancellationToken cancellationToken)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        patience.CancelAfter(Patience);

        try
        {
            return await Ui.OnAsync(element, () => PatternState.Of(element), patience.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }
}
