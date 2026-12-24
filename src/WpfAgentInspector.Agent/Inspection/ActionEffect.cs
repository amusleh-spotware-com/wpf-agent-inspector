using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record ActionEffect(ActedOn Target, PresentationSource? Source, UiCapture Before, KnownRoots Known, bool Full)
{
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);

    public static async Task<ActionEffect> BeforeAsync(object target, bool full, CancellationToken cancellationToken)
    {
        var source = await Ui.OnAsync(target, () => target is Visual visual ? PresentationSource.FromVisual(visual) : null, cancellationToken).ConfigureAwait(false);
        var acted = await ActedOn.ReadAsync(target, cancellationToken).ConfigureAwait(false);
        var before = await RootReader.ReadAsync(source, RootReader.Limit, null, cancellationToken).ConfigureAwait(false);

        return new ActionEffect(acted, source, before, before.Known(), full);
    }

    public async Task<string> AfterAsync(CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        var change = await ChangeAsync(cancellationToken).ConfigureAwait(false);

        while (change.Quiet && clock.Elapsed < Patience && !ModalDialogs.AnyOpen())
        {
            await Task.Delay(Poll, cancellationToken).ConfigureAwait(false);
            change = await ChangeAsync(cancellationToken).ConfigureAwait(false);
        }

        return Full ? "\n" + ChangeText.Full(change)
            : change.Quiet && ModalDialogs.AnyOpen() ? string.Empty
            : "\n" + ChangeText.Compact(change);
    }

    private async Task<UiChange> ChangeAsync(CancellationToken cancellationToken)
    {
        var after = await RootReader.ReadAsync(Source, RootReader.Limit, Full ? null : Before, cancellationToken).ConfigureAwait(false);

        var acted = await ActedOn.ReadAsync(Target.Element, cancellationToken).ConfigureAwait(false);

        return new UiChange(Known.ChangesTo(after.Known()), StateDiff.Between(Before, after, Full), Math.Max(Before.Skipped, after.Skipped)) { State = Target.ChangeTo(acted) };
    }
}
