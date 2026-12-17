using System.Runtime.CompilerServices;

namespace WpfAgentInspector.Agent.Inspection;

internal static class Handles
{
    private const int PruneFloor = 4096;

#if NET9_0_OR_GREATER
    private static readonly Lock Gate = new();
#else
    private static readonly object Gate = new();
#endif
    private static readonly ConditionalWeakTable<object, Slot> Ids = new();
    private static readonly Dictionary<int, WeakReference> Objects = [];
    private static int next;
    private static int pruneAt = PruneFloor;

    public static int IdOf(object target)
    {
        lock (Gate)
        {
            if (Ids.TryGetValue(target, out var slot))
                return slot.Id;

            var id = ++next;

            Ids.Add(target, new Slot(id));
            Objects[id] = new WeakReference(target);
            PruneWhenLarge();

            return id;
        }
    }

    public static string Label(object target) => "e" + IdOf(target).ToString(CultureInfo.InvariantCulture);

    public static object? Find(int id)
    {
        lock (Gate)
            return Objects.TryGetValue(id, out var reference) ? reference.Target : null;
    }

    public static bool TryParse(string text, out int id)
    {
        id = 0;

        return text.Length > 1
            && text[0] is 'e' or 'E'
            && TextScan.TryParseInteger(text, 1, text.Length - 1, out id);
    }

    private static void PruneWhenLarge()
    {
        if (Objects.Count < pruneAt)
            return;

        foreach (var dead in Objects.Where(static pair => !pair.Value.IsAlive).Select(static pair => pair.Key).ToArray())
            Objects.Remove(dead);

        pruneAt = Math.Max(PruneFloor, Objects.Count * 2);
    }

    private sealed class Slot(int id)
    {
        public int Id { get; } = id;
    }
}
