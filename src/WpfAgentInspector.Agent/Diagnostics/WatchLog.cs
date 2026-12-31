using System.Diagnostics;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed record WatchRecord(long Sequence, string Element, string Path, string Text, bool CallerSkipped);

internal sealed record WatchPage(IReadOnlyList<WatchRecord> Changes, bool Dropped);

internal static class WatchLog
{
    public const int Capacity = 1000;

#if NET9_0_OR_GREATER
    private static readonly Lock Gate = new();
#else
    private static readonly object Gate = new();
#endif
    private static readonly Queue<WatchRecord> Records = new(Capacity);
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static long sequence;

    public static long Last
    {
        get
        {
            lock (Gate)
                return sequence;
        }
    }

    public static void RestartClock()
    {
        lock (Gate)
            Clock.Restart();
    }

    public static void Add(string element, string path, string change, bool callerSkipped)
    {
        lock (Gate)
        {
            if (Records.Count >= Capacity)
                Records.Dequeue();

            sequence++;
            Records.Enqueue(new WatchRecord(sequence, element, path, Texts.Invariant($"#{sequence} +{Clock.Elapsed.TotalSeconds:0.000}s {change}"), callerSkipped));
        }
    }

    public static WatchPage Since(long after, string? element, string? path)
    {
        lock (Gate)
        {
            var changes = Records.Where(record => record.Sequence > after && (element is null || record.Element == element) && (path is null || record.Path == path)).ToList();

            return new WatchPage(changes, Records.Count > 0 && Records.Peek().Sequence > after + 1);
        }
    }
}
