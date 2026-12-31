using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class InputCommands
{
    public const string ModalNote = " sent - the app opened a modal dialog and waits for it to close\nnext: call dialogs to read and answer it";

    public static void Register(CommandRouter router)
    {
        router.Add("interact", InteractAsync);
        router.Add("send_input", SendInputCommand.SendAsync);
        router.Add("set_focus", FocusAsync);
    }

    public static async Task<string> EffectAsync(ActionEffect? before, CancellationToken cancellationToken) =>
        (before is null ? string.Empty : await before.AfterAsync(cancellationToken).ConfigureAwait(false)) + (ModalDialogs.AnyOpen() ? "\nthe app opened a modal dialog - call dialogs to read and answer it" : string.Empty);

    public static bool Focus(object target) => target switch
    {
        System.Windows.Controls.TextBox box => box.Focus() | Keyboard.Focus(box) is not null && CaretToEnd(box),
        UIElement element => element.Focus() | Keyboard.Focus(element) is not null,
        ContentElement content => content.Focus(),
        _ => false,
    };

    public static Dispatcher? DispatcherOf(object target) => (target as DispatcherObject)?.Dispatcher;

    private static async Task<CommandResult> InteractAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var selector = arguments.Required("element");
        var target = await ElementSelector.ResolveAsync(selector, cancellationToken).ConfigureAwait(false);
        var action = Patterns.Canonical(arguments.Text("action") ?? "click");
        var before = action is "patterns" ? null : await ActionEffect.BeforeAsync(target, arguments.Flag("diff"), cancellationToken).ConfigureAwait(false);

        if (action is "close" && target is Window window)
            return CommandResult.Of(await WindowActions.CloseAsync(window, cancellationToken).ConfigureAwait(false) + await EffectAsync(before, cancellationToken).ConfigureAwait(false));

        var cover = await MouseCover.NoteAsync(target, MouseCover.Matters(action), cancellationToken).ConfigureAwait(false);

        if (await Ui.WatchAsync(target, () => Patterns.Apply(target, action, arguments.Text("value")), ModalDialogs.AnyOpen, cancellationToken).ConfigureAwait(false) is not { } done)
            return CommandResult.Of(action + " " + selector + ModalNote + cover);

        await Ui.SettleAsync(DispatcherOf(target), cancellationToken).ConfigureAwait(false);

        var state = await Ui.OnAsync(target, () => Describe.Node(target) + Patterns.State(target), cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(done + cover + "\nnow: " + state + await EffectAsync(before, cancellationToken).ConfigureAwait(false));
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

    private static bool CaretToEnd(System.Windows.Controls.TextBox box)
    {
        box.CaretIndex = box.Text.Length;

        return true;
    }
}
