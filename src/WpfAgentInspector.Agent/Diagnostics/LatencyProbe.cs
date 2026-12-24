using System.Diagnostics;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed record LatencyFacts(double Median, double Worst, int Samples, bool StillBlocked);

internal static class LatencyProbe
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan LeastPatience = TimeSpan.FromMilliseconds(250);

    public static double Milliseconds(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    public static async Task<LatencyFacts> SampleAsync(Dispatcher dispatcher, TimeSpan window, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        var samples = new List<double>();

        while (clock.Elapsed < window)
        {
            var left = window - clock.Elapsed;
            var asked = Stopwatch.GetTimestamp();
            var answered = await TryAsync(dispatcher, Stopwatch.GetTimestamp, DispatcherPriority.Input, left > LeastPatience ? left : LeastPatience, cancellationToken).ConfigureAwait(false);

            samples.Add(Milliseconds((answered ?? Stopwatch.GetTimestamp()) - asked));

            if (answered is null)
                return Facts(samples, stillBlocked: !dispatcher.HasShutdownStarted);

            await Task.Delay(Interval, cancellationToken).ConfigureAwait(false);
        }

        return Facts(samples, stillBlocked: false);
    }

    public static async Task<T?> TryAsync<T>(Dispatcher dispatcher, Func<T> work, DispatcherPriority priority, TimeSpan patience, CancellationToken cancellationToken)
        where T : struct
    {
        var operation = dispatcher.InvokeAsync(work, priority, cancellationToken);

        try
        {
            return await Deadlines.WithinAsync(operation.Task, patience, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is TimeoutException || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            operation.Abort();

            return null;
        }
    }

    public static LatencyFacts Facts(List<double> samples, bool stillBlocked)
    {
        samples.Sort();

        return new LatencyFacts(samples[(samples.Count - 1) / 2], samples[samples.Count - 1], samples.Count, stillBlocked);
    }
}
