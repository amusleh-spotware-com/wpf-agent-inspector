using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using WpfLens.Agent.Hosting;
using WpfLens.Agent.Inspection;

namespace WpfLens.Agent.Commands;

internal static class TreeCommands
{
    private const int AncestorLimit = 6;

    public static void Register(CommandRouter router)
    {
        router.Add("get_tree", TreeAsync);
        router.Add("find_elements", FindAsync);
        router.Add("element_at", ElementAtAsync);
        router.Add("get_focus", FocusAsync);
        router.Add("app_info", AppInfo.DescribeAsync);
    }

    private static async Task<CommandResult> TreeAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var options = new TreeOptions(
            TreeChildren.Parse(arguments.Text("tree")),
            arguments.Integer("depth", 12, 0, 200),
            arguments.Integer("max", 400, 1, 5000),
            arguments.Flag("parts"));
        var writer = new TreeWriter(options);

        if (arguments.Text("element") is { Length: > 0 } selector)
        {
            var node = await ElementSelector.ResolveAsync(selector, cancellationToken).ConfigureAwait(false);

            await Ui.OnAsync(node, () => Written(writer, node, null), cancellationToken).ConfigureAwait(false);

            return CommandResult.Of(writer.Render(1));
        }

        var scan = await UiRoots.ScanAsync(arguments.Flag("hidden"), cancellationToken).ConfigureAwait(false);

        foreach (var root in scan.Roots)
            await Ui.RunAsync(root.Dispatcher, () => Written(writer, root.Visual, RootSuffix(root)), cancellationToken).ConfigureAwait(false);

        return scan switch
        {
            { Roots.Count: 0, Busy: > 0 } => throw AgentErrors.UiBusy(),
            { Roots.Count: 0 } => throw AgentErrors.NoWindow(),
            _ => CommandResult.Of(writer.Render(scan.Roots.Count) + scan.Note),
        };
    }

    private static bool Written(TreeWriter writer, object node, string? suffix)
    {
        writer.Write(node, 0, suffix);

        return true;
    }

    public static string RootSuffix(UiRoot root) =>
        (root.IsPopup ? " popup" : string.Empty) + (root.Visible ? string.Empty : " invisible") + " thread=" + root.Dispatcher.Thread.ManagedThreadId.ToString(CultureInfo.InvariantCulture);

    private static async Task<CommandResult> FindAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var filter = ElementFilter.From(arguments);
        var limit = arguments.Integer("max", 50, 1, 2000);
        var found = new List<string>();
        var total = 0;

        foreach (var scope in await ScopesAsync(arguments.Text("root"), cancellationToken).ConfigureAwait(false))
        {
            var (lines, count) = await Ui.OnAsync(scope, () => filter.Search(scope, limit - found.Count), cancellationToken).ConfigureAwait(false);

            found.AddRange(lines);
            total += count;
        }

        var summary = total > found.Count
            ? found.Count.ToString(CultureInfo.InvariantCulture) + "/" + total.ToString(CultureInfo.InvariantCulture) + " elements truncated - narrow with type=, name=, text= or root="
            : found.Count.ToString(CultureInfo.InvariantCulture) + " elements";

        return CommandResult.Of(summary + (found.Count is 0 ? string.Empty : "\n" + string.Join("\n", found)));
    }

    private static async Task<IReadOnlyList<object>> ScopesAsync(string? root, CancellationToken cancellationToken) =>
        root is { Length: > 0 }
            ? [await ElementSelector.ResolveAsync(root, cancellationToken).ConfigureAwait(false)]
            : (await UiRoots.AllAsync(includeHidden: true, cancellationToken).ConfigureAwait(false)).Select(static root => (object)root.Visual).ToList();

    private static async Task<CommandResult> ElementAtAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var screen = await ScreenPointAsync(arguments, cancellationToken).ConfigureAwait(false);
        var parts = arguments.Flag("parts");
        var roots = await UiRoots.AllAsync(includeHidden: false, cancellationToken).ConfigureAwait(false);

        foreach (var root in roots.OrderByDescending(static root => root.IsPopup))
        {
            if (await Ui.RunAsync(root.Dispatcher, () => HitTest(root.Visual, screen, parts), cancellationToken).ConfigureAwait(false) is { } hit)
                return CommandResult.Of(hit);
        }

        return CommandResult.Of(Texts.Invariant($"0 elements at screen ({screen.X:0},{screen.Y:0}) - the point is outside every WPF window of this app"));
    }

    private static async Task<Point> ScreenPointAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        if (arguments.Flag("mouse"))
            return NativeMethods.GetCursorPos(out var cursor) ? new Point(cursor.X, cursor.Y) : throw AgentErrors.Failed("the cursor position could not be read", "pass x= and y=");

        var local = new Point(arguments.Number("x") ?? throw AgentErrors.Missing("x"), arguments.Number("y") ?? throw AgentErrors.Missing("y"));

        if (arguments.Text("element") is not { Length: > 0 } selector)
            return local;

        var relative = await ElementSelector.ResolveAsync(selector, cancellationToken).ConfigureAwait(false);

        return await Ui.OnAsync(relative, () => relative is Visual visual ? visual.PointToScreen(local) : throw AgentErrors.Unsupported("element= must be a visual", "pass a UI element id"), cancellationToken).ConfigureAwait(false);
    }

    private static string? HitTest(Visual root, Point screen, bool parts)
    {
        var local = root.PointFromScreen(screen);

        if (root is UIElement element && !new Rect(element.RenderSize).Contains(local))
            return null;

        if (TopmostHit(root, local) is not { } hit)
            return null;

        var target = parts ? hit : FirstOwned(hit);

        return Describe.Node(target) + "\nin: " + string.Join(" > ", Ancestors(target).Select(Describe.Short));
    }

    private static DependencyObject FirstOwned(DependencyObject hit)
    {
        var current = hit;

        while (Describe.IsTemplatePart(current) && TreeChildren.Parent(current) is { } parent)
            current = parent;

        return current;
    }

    private static IEnumerable<DependencyObject> Ancestors(DependencyObject node)
    {
        var current = TreeChildren.Parent(node);

        for (var count = 0; current is not null && count < AncestorLimit; current = TreeChildren.Parent(current))
        {
            if (Describe.IsTemplatePart(current))
                continue;

            count++;

            yield return current;
        }
    }

    private static async Task<CommandResult> FocusAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var lines = new List<string>();
        var roots = await UiRoots.AllAsync(includeHidden: false, cancellationToken).ConfigureAwait(false);

        foreach (var dispatcher in roots.Select(static root => root.Dispatcher).Distinct())
            lines.AddRange(await Ui.RunAsync(dispatcher, ThreadFocus, cancellationToken).ConfigureAwait(false));

        foreach (var root in roots.Where(static root => root.Visual is Window))
            lines.AddRange(await Ui.RunAsync(root.Dispatcher, () => LogicalFocus((Window)root.Visual).ToList(), cancellationToken).ConfigureAwait(false));

        return CommandResult.Of(lines.Count is 0 ? "no element has focus" : string.Join("\n", lines));
    }

    private static List<string> ThreadFocus()
    {
        var thread = " (thread " + Environment.CurrentManagedThreadId.ToString(CultureInfo.InvariantCulture) + ")";
        var lines = new List<string>();

        if (Keyboard.FocusedElement is { } focused)
            lines.Add("keyboard: " + Describe.Node(focused) + thread);

        if (Mouse.DirectlyOver is { } over)
            lines.Add("mouse over: " + Describe.Short(over) + thread);

        return lines;
    }

    private static IEnumerable<string> LogicalFocus(Window window)
    {
        if (window.IsActive)
            yield return "active window: " + Describe.Short(window);

        if (FocusManager.GetFocusedElement(window) is { } logical)
            yield return "logical focus in " + Describe.Short(window) + ": " + Describe.Short(logical);
    }

    private static DependencyObject? TopmostHit(Visual root, Point local)
    {
        DependencyObject? topmost = null;

        VisualTreeHelper.HitTest(root, SkipInvisibleToTheMouse, result =>
        {
            topmost = result.VisualHit;

            return HitTestResultBehavior.Stop;
        }, new PointHitTestParameters(local));

        return topmost;
    }

    private static HitTestFilterBehavior SkipInvisibleToTheMouse(DependencyObject candidate) => candidate switch
    {
        System.Windows.Documents.AdornerLayer => HitTestFilterBehavior.ContinueSkipSelfAndChildren,
        UIElement { IsHitTestVisible: false } or UIElement { IsVisible: false } => HitTestFilterBehavior.ContinueSkipSelfAndChildren,
        _ => HitTestFilterBehavior.Continue,
    };
}
