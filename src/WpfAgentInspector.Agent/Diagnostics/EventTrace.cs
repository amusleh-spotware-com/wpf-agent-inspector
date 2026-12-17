using System.Runtime.CompilerServices;
using System.Windows;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal sealed class EventRecord(long sequence, double seconds, string name, string source)
{
    public long Sequence { get; } = sequence;

    public double Seconds { get; } = seconds;

    public string Name { get; } = name;

    public string Source { get; } = source;

    public int Route { get; set; } = 1;

    public string? HandledBy { get; set; }

    public string Render() =>
        Texts.Invariant($"#{Sequence} +{Seconds:0.000}s {Name}  src={Source}  route={Route}  handled={HandledBy ?? "no"}");
}

internal static class EventTrace
{
    private const int Capacity = 1000;

    private static readonly string[] Noisy =
    [
        "MouseMove", "PreviewMouseMove", "QueryCursor", "PreviewQueryCursor", "GiveFeedback", "PreviewGiveFeedback",
        "QueryContinueDrag", "PreviewQueryContinueDrag", "MouseEnter", "MouseLeave",
    ];

#if NET9_0_OR_GREATER
    private static readonly Lock Gate = new();
#else
    private static readonly object Gate = new();
#endif
    private static readonly Queue<EventRecord> Records = new(Capacity);
    private static readonly RoutedEventHandler Handler = OnEvent;
    private static ConditionalWeakTable<RoutedEventArgs, EventRecord> live = new();
    private static HashSet<string>? wanted;
    private static WeakReference? scope;
    private static long sequence;
    private static DateTime startedUtc = DateTime.UtcNow;
    private static bool registered;
    private static volatile bool enabled;

    public static bool Enabled => enabled;

    public static void Start(IReadOnlyCollection<string> names, object? root, bool clear)
    {
        lock (Gate)
        {
            wanted = names.Count is 0 ? null : new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
            scope = root is null ? null : new WeakReference(root);
            startedUtc = DateTime.UtcNow;

            if (clear)
                ClearLocked();

            EnsureRegistered();
            enabled = true;
        }
    }

    public static void Disable() => enabled = false;

    public static void Clear()
    {
        lock (Gate)
            ClearLocked();
    }

    public static EventRecord[] Since(long after)
    {
        lock (Gate)
            return [.. Records.Where(record => record.Sequence > after)];
    }

    private static void ClearLocked()
    {
        Records.Clear();
        live = new ConditionalWeakTable<RoutedEventArgs, EventRecord>();
    }

    private static void EnsureRegistered()
    {
        if (registered)
            return;

        foreach (var routedEvent in EventManager.GetRoutedEvents())
        {
            EventManager.RegisterClassHandler(typeof(UIElement), routedEvent, Handler, handledEventsToo: true);
            EventManager.RegisterClassHandler(typeof(ContentElement), routedEvent, Handler, handledEventsToo: true);
        }

        registered = true;
    }

    private static void OnEvent(object sender, RoutedEventArgs arguments)
    {
        if (!enabled || !Wanted(arguments.RoutedEvent.Name))
            return;

        lock (Gate)
        {
            if (live.TryGetValue(arguments, out var record))
            {
                Continue(record, sender, arguments);
                return;
            }
        }

        if (InScope(arguments.OriginalSource))
            Begin(sender, arguments);
    }

    private static void Continue(EventRecord record, object sender, RoutedEventArgs arguments)
    {
        record.Route++;

        if (arguments.Handled && record.HandledBy is null)
            record.HandledBy = Describe.Short(sender);
    }

    private static void Begin(object sender, RoutedEventArgs arguments)
    {
        var source = Describe.Short(arguments.OriginalSource ?? sender);
        var name = arguments.RoutedEvent.OwnerType.Name + "." + arguments.RoutedEvent.Name;

        lock (Gate)
        {
            var record = new EventRecord(++sequence, (DateTime.UtcNow - startedUtc).TotalSeconds, name, source);

            if (arguments.Handled)
                record.HandledBy = Describe.Short(sender);

            live.Add(arguments, record);

            if (Records.Count >= Capacity)
                Records.Dequeue();

            Records.Enqueue(record);
        }
    }

    private static bool Wanted(string name) =>
        wanted is { } names ? names.Contains(name) : Array.IndexOf(Noisy, name) < 0 && name.IndexOf("Stylus", StringComparison.Ordinal) < 0;

    private static bool InScope(object? source)
    {
        if (scope?.Target is not DependencyObject root)
            return scope is null;

        for (var current = source as DependencyObject; current is not null; current = TreeChildren.Parent(current))
        {
            if (ReferenceEquals(current, root))
                return true;
        }

        return false;
    }
}
