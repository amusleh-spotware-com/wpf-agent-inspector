using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class SelectorCommands
{
    private const int TextLimit = 80;

    public static void Register(CommandRouter router) => router.Add("stable_selector", StableAsync);

    private static async Task<CommandResult> StableAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var given = arguments.Text("element") is { Length: > 0 } selector ? selector : null;
        var target = given is null ? await FocusedAsync(cancellationToken).ConfigureAwait(false) : await ElementSelector.ResolveAsync(given, cancellationToken).ConfigureAwait(false);
        var secret = await Ui.OnAsync(target, () => PasswordInput.IsTypedInto(target), cancellationToken).ConfigureAwait(false);
        var stable = given is null ? null : await FirstExactAsync(target, cancellationToken).ConfigureAwait(false);

        return CommandResult.Of((secret ? "secret" : "plain") + "\n" + stable);
    }

    private static async Task<object> FocusedAsync(CancellationToken cancellationToken)
    {
        var main = (await UiRoots.MainAsync(cancellationToken).ConfigureAwait(false)).Visual;

        return await Ui.OnAsync(main, () => PasswordInput.Focused(main), cancellationToken).ConfigureAwait(false);
    }

    private static async Task<string?> FirstExactAsync(object target, CancellationToken cancellationToken)
    {
        foreach (var candidate in await Ui.OnAsync(target, () => Candidates(target), cancellationToken).ConfigureAwait(false))
        {
            if (await PicksAsync(candidate, target, cancellationToken).ConfigureAwait(false))
                return candidate;
        }

        return await IndexedAsync(target, cancellationToken).ConfigureAwait(false) is { } indexed && await PicksAsync(indexed, target, cancellationToken).ConfigureAwait(false) ? indexed : null;
    }

    private static List<string> Candidates(object node)
    {
        var candidates = new List<string>();

        if (Describe.AutomationIdOf(node) is { } automationId)
            candidates.Add("@" + automationId);

        if (Describe.NameOf(node) is { } name)
            candidates.AddRange(["#" + name, node.GetType().Name + "#" + name]);

        if (node is not TextBoxBase && Texts.Of(node) is { Length: > 0 and <= TextLimit } text)
            candidates.Add("\"" + text + "\"");

        return candidates;
    }

    private static async Task<bool> PicksAsync(string candidate, object target, CancellationToken cancellationToken)
    {
        try
        {
            return ReferenceEquals(await ElementSelector.TryResolveAsync(candidate, cancellationToken).ConfigureAwait(false), target);
        }
        catch (AgentException exception) when (exception.Code is "AmbiguousElement")
        {
            return false;
        }
    }

    private static async Task<string?> IndexedAsync(object target, CancellationToken cancellationToken)
    {
        var type = target.GetType().Name;
        var before = 0;

        foreach (var root in await UiRoots.AllAsync(includeHidden: true, cancellationToken).ConfigureAwait(false))
        {
            var position = await Ui.RunAsync(root.Dispatcher, () => PositionOf(target, root.Visual, type), cancellationToken).ConfigureAwait(false);

            before += position.Before;

            if (position.Found)
                return type + "[" + before.ToString(CultureInfo.InvariantCulture) + "]";
        }

        return null;
    }

    private static TypePosition PositionOf(object target, object root, string type)
    {
        var before = 0;
        var pending = new Stack<object>();

        pending.Push(root);

        while (pending.Count > 0)
        {
            var node = pending.Pop();

            if (ReferenceEquals(node, target))
                return new TypePosition(true, before);

            before += ElementQuery.TypeMatches(node.GetType(), type) ? 1 : 0;
            ElementSelector.PushChildren(pending, node);
        }

        return new TypePosition(false, before);
    }

    private readonly record struct TypePosition(bool Found, int Before);
}

internal static class PasswordInput
{
    public static object Focused(DependencyObject main)
    {
        var focused = new object?[] { Keyboard.FocusedElement, FocusManager.GetFocusedElement(main) }.OfType<object>().ToList();

        return focused.Find(IsTypedInto) ?? focused.FirstOrDefault() ?? main;
    }

    public static bool IsTypedInto(object node) =>
        IsPasswordBox(node) || (node is not TextBoxBase && Contains(node));

    private static bool IsPasswordBox(object node) =>
        node is PasswordBox or FrameworkElement { TemplatedParent: PasswordBox } || TreeWriter.PeerOf(node)?.IsPassword() is true;

    private static bool Contains(object root)
    {
        var pending = new Stack<object>();

        pending.Push(root);

        while (pending.Count > 0)
        {
            var node = pending.Pop();

            if (node is PasswordBox)
                return true;

            ElementSelector.PushChildren(pending, node);
        }

        return false;
    }
}
