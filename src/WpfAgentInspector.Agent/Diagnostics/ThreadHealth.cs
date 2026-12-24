using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed record ThreadHealth(string Name, LatencyFacts Latency, FrameFacts Frames, int? Elements)
{
    private const int ElementLimit = 50_000;

    private static readonly TimeSpan CountPatience = TimeSpan.FromSeconds(1);

    public static IReadOnlyList<Dispatcher> Dispatchers() =>
        [.. Sources().Select(static source => source.Dispatcher).Concat(Application.Current is { } application ? [application.Dispatcher] : []).Where(static dispatcher => !dispatcher.HasShutdownStarted).Distinct()];

    public static async Task<ThreadHealth> MeasureAsync(Dispatcher dispatcher, TimeSpan window, CancellationToken cancellationToken)
    {
        var counter = new FrameCounter();
        LatencyFacts latency;
        FrameFacts frames;

        _ = dispatcher.InvokeAsync(counter.Start, DispatcherPriority.Send, CancellationToken.None);

        try
        {
            latency = await LatencyProbe.SampleAsync(dispatcher, window, cancellationToken).ConfigureAwait(false);
            frames = counter.Facts();
        }
        finally
        {
            _ = dispatcher.InvokeAsync(counter.Stop, DispatcherPriority.Send, CancellationToken.None);
        }

        var elements = latency.StillBlocked ? null : await LatencyProbe.TryAsync(dispatcher, () => Count(dispatcher), DispatcherPriority.Background, CountPatience, cancellationToken).ConfigureAwait(false);

        return new ThreadHealth("UI thread " + dispatcher.Thread.ManagedThreadId.ToString(CultureInfo.InvariantCulture), latency, frames, elements);
    }

    public string Render() =>
        Texts.Invariant($"{Name}: latency p50 {Latency.Median:0.0} ms, max {Latency.Worst:0} ms ({Latency.Samples} samples){(Latency.StillBlocked ? ", still blocked" : string.Empty)}; {Frames.PerSecond:0} fps, longest frame gap {Frames.LongestGap:0} ms; {ElementText()}");

    private string ElementText() => Elements switch
    {
        null => "elements not counted, the thread did not answer",
        >= ElementLimit => "over 50000 visual elements",
        var count => count.Value.ToString(CultureInfo.InvariantCulture) + " visual elements",
    };

    private static PresentationSource[] Sources() =>
        [.. PresentationSource.CurrentSources.OfType<PresentationSource>().Where(static source => !source.IsDisposed)];

    private static int Count(Dispatcher dispatcher)
    {
        var pending = new Stack<DependencyObject>(Sources().Where(source => source.Dispatcher == dispatcher).Select(static source => source.RootVisual).OfType<DependencyObject>());
        var count = 0;

        for (; pending.Count > 0 && count < ElementLimit; count++)
        {
            var node = pending.Pop();

            for (var index = VisualTreeHelper.GetChildrenCount(node) - 1; index >= 0; index--)
                pending.Push(VisualTreeHelper.GetChild(node, index));
        }

        return count;
    }
}
