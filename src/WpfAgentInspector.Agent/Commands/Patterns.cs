using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class Patterns
{
    private const string Expected = "click, toggle, expand, collapse, select, add-to-selection, remove-from-selection, scroll-into-view, set-value, set-range, scroll, close, maximize, minimize, restore or patterns";

    private static readonly string[] Actions =
    [
        "click", "invoke", "toggle", "expand", "collapse", "select", "add-to-selection", "remove-from-selection",
        "scroll-into-view", "set-value", "set-range", "scroll", "close", "maximize", "minimize", "restore", "patterns",
    ];

    private static readonly PatternInterface[] Clicks =
        [PatternInterface.Invoke, PatternInterface.Toggle, PatternInterface.SelectionItem, PatternInterface.ExpandCollapse];

    private static readonly PatternInterface[] Listed =
    [
        PatternInterface.Invoke, PatternInterface.Toggle, PatternInterface.ExpandCollapse, PatternInterface.SelectionItem,
        PatternInterface.Value, PatternInterface.RangeValue, PatternInterface.Scroll, PatternInterface.ScrollItem, PatternInterface.Window,
    ];

    public static string Canonical(string action) =>
        Array.Find(Actions, known => Tokens.Normalize(known) == Tokens.Normalize(action)) ?? throw AgentErrors.Invalid("action", action, Expected);

    public static string Apply(object target, string action, string? value) => action switch
    {
        "patterns" => "patterns: " + string.Join(", ", Supported(target)),
        "click" or "invoke" => Click(target),
        "toggle" => Provider<IToggleProvider>(target, PatternInterface.Toggle).Toggle(action),
        "scroll-into-view" => Do(target, action, () => IntoView(target)),
        "close" or "maximize" or "minimize" or "restore" => Do(target, action, () => ChangeWindow(target, action)),
        _ => Do(target, action, () => Drive(target, action, value)),
    };

    public static bool CanClick(object target) =>
        PeerOf(target) is { } peer && Array.Exists(Clicks, pattern => peer.GetPattern(pattern) is not null);

    public static string State(object target)
    {
        var parts = new List<string>();
        var peer = PeerOf(target);

        if (target is Window window)
            parts.Add("state=" + window.WindowState);

        if (peer?.GetPattern(PatternInterface.Toggle) is IToggleProvider toggle)
            parts.Add("toggle=" + toggle.ToggleState);

        if (peer?.GetPattern(PatternInterface.ExpandCollapse) is IExpandCollapseProvider expand)
            parts.Add("expand=" + expand.ExpandCollapseState);

        if (peer?.GetPattern(PatternInterface.SelectionItem) is ISelectionItemProvider selection)
            parts.Add("selected=" + selection.IsSelected);

        if (peer?.GetPattern(PatternInterface.Value) is IValueProvider valued)
            parts.Add("value=" + Texts.Quote(valued.Value ?? string.Empty, 60));

        return parts.Count is 0 ? string.Empty : " " + string.Join(" ", parts);
    }

    private static AutomationPeer? PeerOf(object target) => TreeWriter.ItemPeerOf(target) ?? TreeWriter.PeerOf(target);

    private static string Click(object target) => PeerOf(target) switch
    {
        { } peer when peer.GetPattern(PatternInterface.Invoke) is IInvokeProvider invoke => Do(target, "invoke", invoke.Invoke),
        { } peer when peer.GetPattern(PatternInterface.Toggle) is IToggleProvider toggle => toggle.Toggle("toggle"),
        { } peer when peer.GetPattern(PatternInterface.SelectionItem) is ISelectionItemProvider selection => Do(target, "select", selection.Select),
        { } peer when peer.GetPattern(PatternInterface.ExpandCollapse) is IExpandCollapseProvider expand => Do(target, "expand/collapse", () => Flip(expand)),
        null => throw Unclickable(target, " has no automation peer"),
        _ => throw Unclickable(target, " cannot be clicked through automation - it supports: " + string.Join(", ", Supported(target))),
    };

    private static AgentException Unclickable(object target, string reason) =>
        AgentErrors.Unsupported(Describe.Short(target) + reason, "send_input click=left element=" + Handles.Label(target));

    private static void Drive(object target, string action, string? value)
    {
        switch (action)
        {
            case "expand":
                Provider<IExpandCollapseProvider>(target, PatternInterface.ExpandCollapse).Expand();
                break;
            case "collapse":
                Provider<IExpandCollapseProvider>(target, PatternInterface.ExpandCollapse).Collapse();
                break;
            case "select":
                Provider<ISelectionItemProvider>(target, PatternInterface.SelectionItem).Select();
                break;
            case "add-to-selection":
                Provider<ISelectionItemProvider>(target, PatternInterface.SelectionItem).AddToSelection();
                break;
            case "remove-from-selection":
                Provider<ISelectionItemProvider>(target, PatternInterface.SelectionItem).RemoveFromSelection();
                break;
            case "set-value":
                Provider<IValueProvider>(target, PatternInterface.Value).SetValue(value ?? throw AgentErrors.Missing("value"));
                break;
            case "set-range":
                Provider<IRangeValueProvider>(target, PatternInterface.RangeValue).SetValue(Number(value));
                break;
            default:
                Scroll(Provider<IScrollProvider>(target, PatternInterface.Scroll), value ?? "down");
                break;
        }
    }

    private static void IntoView(object target)
    {
        switch (target)
        {
            case var _ when PeerOf(target)?.GetPattern(PatternInterface.ScrollItem) is IScrollItemProvider provider:
                provider.ScrollIntoView();
                break;
            case FrameworkElement element:
                element.BringIntoView();
                break;
            case FrameworkContentElement content:
                content.BringIntoView();
                break;
            default:
                throw AgentErrors.Unsupported(Describe.Short(target) + " cannot be scrolled into view", "pass the control that contains it");
        }
    }

    private static void ChangeWindow(object target, string action)
    {
        if (target is not Window && PeerOf(target)?.GetPattern(PatternInterface.Window) is IWindowProvider provider)
            WindowActions.Apply(provider, action);
        else
            WindowActions.Apply(target, action);
    }

    private static string Toggle(this IToggleProvider provider, string action)
    {
        provider.Toggle();

        return action + " -> " + provider.ToggleState;
    }

    private static void Flip(IExpandCollapseProvider provider)
    {
        if (provider.ExpandCollapseState is ExpandCollapseState.Expanded)
            provider.Collapse();
        else
            provider.Expand();
    }

    private static string CommandNote(object target)
    {
        try
        {
            return target is ICommandSource { Command: { } command } source
                ? ": its Command " + command.GetType().Name + " answers CanExecute=" + (command.CanExecute(source.CommandParameter) ? "True" : "False")
                : string.Empty;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return ": its Command's CanExecute threw " + exception.GetType().Name;
        }
    }

    private static string Do(object target, string action, Action work)
    {
        try
        {
            work();
        }
        catch (ElementNotEnabledException)
        {
            throw AgentErrors.Failed(Describe.Short(target) + " is disabled" + CommandNote(target), "enable it first - get_datacontext shows each command's CanExecute, get_property name=IsEnabled shows what disables it");
        }

        return action + " " + Describe.Short(target);
    }

    private static T Provider<T>(object target, PatternInterface pattern)
        where T : class
    {
        var peer = PeerOf(target) ?? throw AgentErrors.Unsupported(Describe.Short(target) + " has no automation peer", "interact with a control");

        return peer.GetPattern(pattern) as T ?? throw AgentErrors.Unsupported(Describe.Short(target) + " does not support " + pattern + " - it supports: " + string.Join(", ", Supported(target)), "pick an action from interact action=patterns");
    }

    private static IEnumerable<string> Supported(object target)
    {
        var peer = PeerOf(target);

        return Listed.Where(pattern => peer?.GetPattern(pattern) is not null).Select(static pattern => pattern.ToString()).Concat(OwnAbilities(target, peer)).DefaultIfEmpty("none");
    }

    private static string[] OwnAbilities(object target, AutomationPeer? peer) => target switch
    {
        Window => ["Window (close, maximize, minimize, restore)"],
        FrameworkElement or FrameworkContentElement when peer?.GetPattern(PatternInterface.ScrollItem) is null => ["ScrollIntoView"],
        _ => [],
    };

    private static double Number(string? value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : throw AgentErrors.Invalid("value", value ?? string.Empty, "a number");

    private static void Scroll(IScrollProvider provider, string value)
    {
        var (horizontal, vertical) = Tokens.Normalize(value) switch
        {
            "up" => new ScrollStep(ScrollAmount.NoAmount, ScrollAmount.SmallDecrement),
            "down" => new ScrollStep(ScrollAmount.NoAmount, ScrollAmount.SmallIncrement),
            "pageup" => new ScrollStep(ScrollAmount.NoAmount, ScrollAmount.LargeDecrement),
            "pagedown" => new ScrollStep(ScrollAmount.NoAmount, ScrollAmount.LargeIncrement),
            "left" => new ScrollStep(ScrollAmount.SmallDecrement, ScrollAmount.NoAmount),
            "right" => new ScrollStep(ScrollAmount.SmallIncrement, ScrollAmount.NoAmount),
            _ => throw AgentErrors.Invalid("value", value, "up, down, pageup, pagedown, left or right"),
        };

        provider.Scroll(horizontal, vertical);
    }

    private readonly record struct ScrollStep(ScrollAmount Horizontal, ScrollAmount Vertical);
}
