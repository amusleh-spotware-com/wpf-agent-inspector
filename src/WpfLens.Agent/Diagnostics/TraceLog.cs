using System.Diagnostics;

namespace WpfLens.Agent.Diagnostics;

internal sealed record TraceEntry(long Sequence, DateTime Utc, string Text);

internal static class TraceLog
{
    private const int Capacity = 2000;

#if NET9_0_OR_GREATER
    private static readonly Lock Gate = new();
#else
    private static readonly object Gate = new();
#endif
    private static readonly Queue<TraceEntry> Entries = new(Capacity);
    private static readonly RingListener Listener = new();
    private static long sequence;

    public static DateTime StartedUtc { get; private set; } = DateTime.UtcNow;

    public static void Install()
    {
        StartedUtc = DateTime.UtcNow;
        PresentationTraceSources.Refresh();
        Hook(PresentationTraceSources.DataBindingSource);
        Hook(PresentationTraceSources.ResourceDictionarySource);
        Hook(PresentationTraceSources.MarkupSource);

        if (!Trace.Listeners.Contains(Listener))
            Trace.Listeners.Add(Listener);
    }

    public static void Uninstall()
    {
        Trace.Listeners.Remove(Listener);
        PresentationTraceSources.DataBindingSource.Listeners.Remove(Listener);
        PresentationTraceSources.ResourceDictionarySource.Listeners.Remove(Listener);
        PresentationTraceSources.MarkupSource.Listeners.Remove(Listener);
    }

    public static void Add(string text)
    {
        if (text.Length is 0)
            return;

        lock (Gate)
        {
            if (Entries.Count >= Capacity)
                Entries.Dequeue();

            Entries.Enqueue(new TraceEntry(++sequence, DateTime.UtcNow, text));
        }
    }

    public static TraceEntry[] Snapshot()
    {
        lock (Gate)
            return [.. Entries];
    }

    public static void Clear()
    {
        lock (Gate)
            Entries.Clear();
    }

    public static List<string> Unique(string fragment, int limit) =>
        [.. Snapshot()
            .Where(entry => Inspection.TextScan.ContainsOrdinal(entry.Text, fragment))
            .GroupBy(static entry => entry.Text, StringComparer.Ordinal)
            .Take(limit)
            .Select(static group => "trace: " + group.Key + (group.Count() > 1 ? "  x" + group.Count().ToString(CultureInfo.InvariantCulture) : string.Empty))];

    private static void Hook(TraceSource source)
    {
        if ((source.Switch.Level & SourceLevels.Warning) != SourceLevels.Warning)
            source.Switch.Level |= SourceLevels.Warning;

        if (!source.Listeners.Contains(Listener))
            source.Listeners.Add(Listener);
    }

    private sealed class RingListener : TraceListener
    {
        private readonly StringBuilder pending = new();

        public override void Write(string? message)
        {
            lock (pending)
                pending.Append(message);
        }

        public override void WriteLine(string? message)
        {
            string text;

            lock (pending)
            {
                text = pending.Append(message).ToString().Trim();
                pending.Clear();
            }

            Add(text);
        }
    }
}
