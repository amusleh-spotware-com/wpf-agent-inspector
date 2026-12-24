using System.Diagnostics;
using System.Windows.Media;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed record FrameFacts(double PerSecond, double LongestGap);

internal sealed class FrameCounter
{
    private readonly long started = Stopwatch.GetTimestamp();
    private TimeSpan rendered;
    private long frames;
    private long last;
    private long longest;

    public FrameCounter() => last = started;

    public void Start() => CompositionTarget.Rendering += OnRendering;

    public void Stop() => CompositionTarget.Rendering -= OnRendering;

    public FrameFacts Facts()
    {
        var now = Stopwatch.GetTimestamp();
        var gap = Math.Max(Volatile.Read(ref longest), now - Volatile.Read(ref last));

        return new FrameFacts(Volatile.Read(ref frames) * 1000.0 / LatencyProbe.Milliseconds(now - started), LatencyProbe.Milliseconds(gap));
    }

    private void OnRendering(object? sender, EventArgs arguments)
    {
        if (arguments is not RenderingEventArgs { RenderingTime: var time } || time == rendered)
            return;

        var now = Stopwatch.GetTimestamp();

        rendered = time;
        Volatile.Write(ref longest, Math.Max(longest, now - last));
        Volatile.Write(ref last, now);
        Volatile.Write(ref frames, frames + 1);
    }
}
