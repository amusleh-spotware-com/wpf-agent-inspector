using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class InputCommands
{
    private static readonly TimeSpan OsInputLatency = TimeSpan.FromMilliseconds(80);

    public static void Register(CommandRouter router)
    {
        router.Add("interact", InteractAsync);
        router.Add("send_input", SendAsync);
        router.Add("set_focus", FocusAsync);
    }

    private const string ModalNote = " sent - the app opened a modal dialog and waits for it to close\nnext: call dialogs to read and answer it";

    private static async Task<CommandResult> InteractAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var selector = arguments.Required("element");
        var target = await ElementSelector.ResolveAsync(selector, cancellationToken).ConfigureAwait(false);
        var action = (arguments.Text("action") ?? "click").ToLowerInvariant();
        var value = arguments.Text("value");
        var before = action is "patterns" ? null : await ActionEffect.BeforeAsync(target, arguments.Flag("diff"), cancellationToken).ConfigureAwait(false);

        if (await Ui.WatchAsync(target, () => Patterns.Apply(target, action, value), ModalDialogs.AnyOpen, cancellationToken).ConfigureAwait(false) is not { } done)
            return CommandResult.Of(action + " " + selector + ModalNote);

        await Ui.SettleAsync(DispatcherOf(target), cancellationToken).ConfigureAwait(false);

        var state = await Ui.OnAsync(target, () => Describe.Node(target) + Patterns.State(target), cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(done + "\nnow: " + state + await EffectAsync(before, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<string> EffectAsync(ActionEffect? before, CancellationToken cancellationToken) =>
        (before is null ? string.Empty : await before.AfterAsync(cancellationToken).ConfigureAwait(false)) + (ModalDialogs.AnyOpen() ? "\nthe app opened a modal dialog - call dialogs to read and answer it" : string.Empty);

    private static async Task<CommandResult> SendAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var os = string.Equals(arguments.Text("mode"), "os", StringComparison.OrdinalIgnoreCase);
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);
        var request = new InputRequest(arguments.Text("text"), arguments.Text("keys"), arguments.Text("click"), arguments.Text("element") is { Length: > 0 });

        if (request is { Text: null, Keys: null, Click: null })
            throw AgentErrors.Failed("send_input needs text=, keys= or click=", "pass what to type, which keys to press, or a mouse click");

        var before = await ActionEffect.BeforeAsync(target, arguments.Flag("diff"), cancellationToken).ConfigureAwait(false);
        var steps = await Ui.OnAsync(target, () => os ? SendOs(target, request) : SendWpf(target, request), cancellationToken).ConfigureAwait(false);

        await Ui.SettleAfterAsync(DispatcherOf(target), os ? OsInputLatency : TimeSpan.Zero, cancellationToken).ConfigureAwait(false);

        var focused = await Ui.OnAsync(target, static () => Keyboard.FocusedElement is { } element ? Describe.Node(element) : "nothing", cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(string.Join("; ", steps) + (os ? " (os)" : " (wpf)") + "\nfocus: " + focused + await EffectAsync(before, cancellationToken).ConfigureAwait(false));
    }

    private static List<string> SendWpf(object target, InputRequest request)
    {
        var steps = new List<string>();

        if (request.Focus)
            Focus(target);

        var input = (request.Focus ? target as IInputElement : Keyboard.FocusedElement ?? target as IInputElement) ?? throw AgentErrors.Failed("nothing has keyboard focus", "pass element= to focus first");

        if (request.Click is not null)
            steps.Add(Patterns.Apply(target, "click", null));

        if (request.Text is { Length: > 0 } text)
            steps.Add(WpfInput.Type(input, text));

        foreach (var chord in request.Keys is { } keys ? KeyChord.ParseAll(keys) : [])
            steps.Add(WpfInput.Press(input, chord));

        return steps;
    }

    private static List<string> SendOs(object target, InputRequest request)
    {
        var steps = new List<string>();

        OsInput.Activate(target);

        if (request.Click is { } button)
            steps.Add(OsInput.Click(target, button));
        else if (request.Focus)
            Focus(target);

        if (request.Text is { Length: > 0 } text)
            steps.Add(OsInput.Type(text));

        foreach (var chord in request.Keys is { } keys ? KeyChord.ParseAll(keys) : [])
            steps.Add(OsInput.Press(chord));

        return steps;
    }

    private static async Task<CommandResult> FocusAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveAsync(arguments.Required("element"), cancellationToken).ConfigureAwait(false);
        var activate = arguments.Flag("activate");
        var scroll = arguments.Flag("bringIntoView");

        await Ui.OnAsync(target, () => FocusTarget(target, activate, scroll), cancellationToken).ConfigureAwait(false);
        await Ui.SettleAsync(DispatcherOf(target), cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(await Ui.OnAsync(target, () => "focus: " + (Keyboard.FocusedElement is { } element ? Describe.Node(element) : "nothing - the element is not focusable"), cancellationToken).ConfigureAwait(false));
    }

    private static bool FocusTarget(object target, bool activate, bool scroll)
    {
        if (activate)
            OsInput.Activate(target);

        if (scroll && target is FrameworkElement element)
            element.BringIntoView();

        return Focus(target);
    }

    private static bool Focus(object target) => target switch
    {
        System.Windows.Controls.TextBox box => box.Focus() | Keyboard.Focus(box) is not null && CaretToEnd(box),
        UIElement element => element.Focus() | Keyboard.Focus(element) is not null,
        ContentElement content => content.Focus(),
        _ => false,
    };

    private static bool CaretToEnd(System.Windows.Controls.TextBox box)
    {
        box.CaretIndex = box.Text.Length;

        return true;
    }

    private static Dispatcher? DispatcherOf(object target) => (target as DispatcherObject)?.Dispatcher;

    private sealed record InputRequest(string? Text, string? Keys, string? Click, bool Focus);
}

internal static class Patterns
{
    private static readonly PatternInterface[] Listed =
    [
        PatternInterface.Invoke, PatternInterface.Toggle, PatternInterface.ExpandCollapse, PatternInterface.SelectionItem,
        PatternInterface.Value, PatternInterface.RangeValue, PatternInterface.Scroll, PatternInterface.ScrollItem, PatternInterface.Window,
    ];

    public static string Apply(object target, string action, string? value)
    {
        var peer = TreeWriter.ItemPeerOf(target) ?? TreeWriter.PeerOf(target) ?? throw AgentErrors.Unsupported(Describe.Short(target) + " has no automation peer", "interact with a control");

        return action switch
        {
            "patterns" => "patterns: " + string.Join(", ", Supported(peer)),
            "click" or "invoke" => Click(peer, target),
            "toggle" => Provider<IToggleProvider>(peer, PatternInterface.Toggle, target).Toggle(action),
            "expand" => Do(target, action, () => Provider<IExpandCollapseProvider>(peer, PatternInterface.ExpandCollapse, target).Expand()),
            "collapse" => Do(target, action, () => Provider<IExpandCollapseProvider>(peer, PatternInterface.ExpandCollapse, target).Collapse()),
            "select" => Do(target, action, () => Provider<ISelectionItemProvider>(peer, PatternInterface.SelectionItem, target).Select()),
            "add-to-selection" => Do(target, action, () => Provider<ISelectionItemProvider>(peer, PatternInterface.SelectionItem, target).AddToSelection()),
            "remove-from-selection" => Do(target, action, () => Provider<ISelectionItemProvider>(peer, PatternInterface.SelectionItem, target).RemoveFromSelection()),
            "scroll-into-view" => Do(target, action, () => Provider<IScrollItemProvider>(peer, PatternInterface.ScrollItem, target).ScrollIntoView()),
            "set-value" => Do(target, action, () => Provider<IValueProvider>(peer, PatternInterface.Value, target).SetValue(value ?? throw AgentErrors.Missing("value"))),
            "set-range" => Do(target, action, () => Provider<IRangeValueProvider>(peer, PatternInterface.RangeValue, target).SetValue(Number(value))),
            "scroll" => Do(target, action, () => Scroll(Provider<IScrollProvider>(peer, PatternInterface.Scroll, target), value)),
            "close" or "maximize" or "minimize" or "restore" => Do(target, action, () => WindowAction(Provider<IWindowProvider>(peer, PatternInterface.Window, target), action)),
            _ => throw AgentErrors.Invalid("action", action, "click, toggle, expand, collapse, select, add-to-selection, remove-from-selection, scroll-into-view, set-value, set-range, scroll, close, maximize, minimize, restore or patterns"),
        };
    }

    public static string State(object target)
    {
        if ((TreeWriter.ItemPeerOf(target) ?? TreeWriter.PeerOf(target)) is not { } peer)
            return string.Empty;

        var parts = new List<string>();

        if (peer.GetPattern(PatternInterface.Toggle) is IToggleProvider toggle)
            parts.Add("toggle=" + toggle.ToggleState);

        if (peer.GetPattern(PatternInterface.ExpandCollapse) is IExpandCollapseProvider expand)
            parts.Add("expand=" + expand.ExpandCollapseState);

        if (peer.GetPattern(PatternInterface.SelectionItem) is ISelectionItemProvider selection)
            parts.Add("selected=" + selection.IsSelected);

        if (peer.GetPattern(PatternInterface.Value) is IValueProvider valued)
            parts.Add("value=" + Texts.Quote(valued.Value ?? string.Empty, 60));

        return parts.Count is 0 ? string.Empty : " " + string.Join(" ", parts);
    }

    private static string Click(AutomationPeer peer, object target) => peer switch
    {
        _ when peer.GetPattern(PatternInterface.Invoke) is IInvokeProvider invoke => Do(target, "invoke", invoke.Invoke),
        _ when peer.GetPattern(PatternInterface.Toggle) is IToggleProvider toggle => toggle.Toggle("toggle"),
        _ when peer.GetPattern(PatternInterface.SelectionItem) is ISelectionItemProvider selection => Do(target, "select", selection.Select),
        _ when peer.GetPattern(PatternInterface.ExpandCollapse) is IExpandCollapseProvider expand => Do(target, "expand/collapse", () => Flip(expand)),
        _ => throw AgentErrors.Unsupported(Describe.Short(target) + " cannot be clicked through automation - it supports: " + string.Join(", ", Supported(peer)), "use send_input click=left mode=os, or interact with its parent control"),
    };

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
            return target is System.Windows.Input.ICommandSource { Command: { } command } source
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

    private static T Provider<T>(AutomationPeer peer, PatternInterface pattern, object target)
        where T : class =>
        peer.GetPattern(pattern) as T ?? throw AgentErrors.Unsupported(Describe.Short(target) + " does not support " + pattern + " - it supports: " + string.Join(", ", Supported(peer)), "pick an action from interact action=patterns");

    private static IEnumerable<string> Supported(AutomationPeer peer) =>
        Listed.Where(pattern => peer.GetPattern(pattern) is not null).Select(static pattern => pattern.ToString()).DefaultIfEmpty("none");

    private static double Number(string? value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : throw AgentErrors.Invalid("value", value ?? string.Empty, "a number");

    private static void Scroll(IScrollProvider provider, string? value)
    {
        var (horizontal, vertical) = (value ?? "down").ToLowerInvariant() switch
        {
            "up" => new ScrollStep(ScrollAmount.NoAmount, ScrollAmount.SmallDecrement),
            "down" => new ScrollStep(ScrollAmount.NoAmount, ScrollAmount.SmallIncrement),
            "pageup" => new ScrollStep(ScrollAmount.NoAmount, ScrollAmount.LargeDecrement),
            "pagedown" => new ScrollStep(ScrollAmount.NoAmount, ScrollAmount.LargeIncrement),
            "left" => new ScrollStep(ScrollAmount.SmallDecrement, ScrollAmount.NoAmount),
            "right" => new ScrollStep(ScrollAmount.SmallIncrement, ScrollAmount.NoAmount),
            var other => throw AgentErrors.Invalid("value", other, "up, down, pageup, pagedown, left or right"),
        };

        provider.Scroll(horizontal, vertical);
    }

    private readonly record struct ScrollStep(ScrollAmount Horizontal, ScrollAmount Vertical);

    private static void WindowAction(IWindowProvider provider, string action)
    {
        switch (action)
        {
            case "close":
                provider.Close();
                break;
            case "maximize":
                provider.SetVisualState(WindowVisualState.Maximized);
                break;
            case "minimize":
                provider.SetVisualState(WindowVisualState.Minimized);
                break;
            default:
                provider.SetVisualState(WindowVisualState.Normal);
                break;
        }
    }
}
