using System.Collections.Concurrent;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal sealed class StoredSnapshot(List<string> lines, bool partial, WeakReference root, KnownRoots windows)
{
    public KnownRoots Windows { get; } = windows;

    public List<string> Lines { get; } = lines;

    public bool Partial { get; } = partial;

    public WeakReference Root { get; } = root;
}

internal static class CheckCommands
{
    private const int FailureShot = 1200;
    private const string DefaultSnapshot = "last";
    private const int MaxSnapshots = 32;

    private static readonly ConcurrentDictionary<string, StoredSnapshot> Snapshots = new(StringComparer.Ordinal);

    public static void Register(CommandRouter router)
    {
        router.Add("assert", AssertAsync);
        router.Add("snapshot", SnapshotAsync);
    }

    private static async Task<CommandResult> AssertAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var selector = arguments.Required("element");
        var condition = new ElementCondition(arguments.Text("property"), arguments.Text("equals"), arguments.Flag("gone"));
        var element = await WaitCommands.FindAsync(selector, cancellationToken).ConfigureAwait(false);

        if (await MetAsync(selector, condition, element, cancellationToken).ConfigureAwait(false) is { } met)
            return CommandResult.Of("PASS " + met);

        var actual = element is null ? "not found" : await Ui.OnAsync(element, () => condition.Current(element), cancellationToken).ConfigureAwait(false);
        var shot = element is null || condition.Gone ? null : await ShotAsync(element, cancellationToken).ConfigureAwait(false);

        return new CommandResult("FAIL expected " + condition.Describe(selector) + "\nactual: " + actual + (shot is { } taken ? "\n" + taken.Text : string.Empty), shot?.Png);
    }

    private static async Task<string?> MetAsync(string selector, ElementCondition condition, object? element, CancellationToken cancellationToken) =>
        condition.Gone ? element is null ? selector + " is gone" : null
        : element is null ? null
        : await Ui.OnAsync(element, () => condition.Check(element), cancellationToken).ConfigureAwait(false);

    private static async Task<Snapshot?> ShotAsync(object element, CancellationToken cancellationToken)
    {
        try
        {
            return await Ui.OnAsync(element, () => Capture.Png(element, FailureShot), cancellationToken).ConfigureAwait(false);
        }
        catch (AgentException)
        {
            return null;
        }
    }

    private static Task<CommandResult> SnapshotAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var name = arguments.Text("name") ?? DefaultSnapshot;

        return (arguments.Text("action") ?? "take").ToLowerInvariant() switch
        {
            "take" => TakeAsync(name, arguments.Text("element"), cancellationToken),
            "diff" => DiffAsync(name, cancellationToken),
            var other => throw AgentErrors.Failed("snapshot takes action=take or action=diff, not '" + other + "'", "take a snapshot, act, then diff against it"),
        };
    }

    private static async Task<CommandResult> TakeAsync(string name, string? element, CancellationToken cancellationToken)
    {
        if (Snapshots.Count >= MaxSnapshots && !Snapshots.ContainsKey(name))
            throw AgentErrors.Failed("already " + MaxSnapshots.ToString(CultureInfo.InvariantCulture) + " snapshot names in this app", "reuse a name, or keep the default name=last");

        var target = await ElementSelector.ResolveOrMainAsync(element, cancellationToken).ConfigureAwait(false);
        var capture = await Ui.OnAsync(target, () => TreeSnapshot.Capture(target), cancellationToken).ConfigureAwait(false);

        Snapshots[name] = new StoredSnapshot(capture.Lines, capture.Partial, new WeakReference(capture.Root), await WindowsAsync(cancellationToken).ConfigureAwait(false));

        return CommandResult.Of("snapshot '" + name + "' of " + await Ui.OnAsync(target, () => Describe.Short(target), cancellationToken).ConfigureAwait(false) + " - " + capture.Lines.Count.ToString(CultureInfo.InvariantCulture) + " nodes" + (capture.Partial ? " (partial)" : string.Empty));
    }

    private static async Task<CommandResult> DiffAsync(string name, CancellationToken cancellationToken)
    {
        var stored = Snapshots.TryGetValue(name, out var found) ? found : throw AgentErrors.Failed("no snapshot named '" + name + "'", "take one first with snapshot action=take name=" + name);
        var root = stored.Root.Target ?? throw AgentErrors.Failed("the element snapshot '" + name + "' was taken of is gone", "take a new snapshot of an element that is still open");
        var before = new TreeCapture(stored.Lines, stored.Partial, root);
        var windows = await WindowsAsync(cancellationToken).ConfigureAwait(false);
        var tree = await Ui.OnAsync(root, () => TreeSnapshot.Diff(before, TreeSnapshot.Capture(root)), cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(string.Join("\n", ["against snapshot '" + name + "':", .. stored.Windows.ChangesTo(windows), tree + ChangeText.Missed(Math.Max(stored.Windows.Skipped, windows.Skipped))]));
    }

    private static async Task<KnownRoots> WindowsAsync(CancellationToken cancellationToken) =>
        (await RootReader.ReadAsync(null, 1, null, cancellationToken).ConfigureAwait(false)).Known();
}
