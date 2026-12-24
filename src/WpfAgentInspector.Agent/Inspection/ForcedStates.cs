using System.Runtime.CompilerServices;
using System.Windows;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record ForcedState(string Name, Func<string> Undo);

internal static class ForcedStates
{
    private const string AlreadyChanged = " (real input or the app had already changed it)";

    private static readonly ConditionalWeakTable<DependencyObject, Stack<ForcedState>> Store = new();

    public static string BuiltIn(FrameworkElement element, string state) =>
        state is BuiltInStates.Disabled ? Disable(element) : string.Join(", ", BuiltInStates.Keys(element, state).Select(key => Set(element, key)));

    public static string Visual(FrameworkElement element, StateTarget target)
    {
        var group = target.Group;
        var previous = group.Group.CurrentState;
        var from = previous?.Name ?? "(none)";

        if (!group.GoTo(target.State.Name))
            throw AgentErrors.Failed("VisualStateManager answered false for " + target.State.Name + " on " + Describe.Short(element) + "; " + group.Name + " stays in " + from, "call force_state without state= to list its states, or force one of hover, pressed, focused, disabled");

        Remember(element, group.Name, () => Leave(target, previous));

        return group.Name + " " + from + " -> " + target.State.Name;
    }

    public static List<string> Restore(FrameworkElement element)
    {
        List<string> restored = [];

        while (Store.TryGetValue(element, out var states) && states.Count > 0)
        {
            var forced = states.Pop();

            restored.Add(forced.Name + forced.Undo());
        }

        return restored;
    }

    private static void Remember(FrameworkElement element, string name, Func<string> undo) =>
        Store.GetOrCreateValue(element).Push(new ForcedState(name, undo));

    private static string Set(FrameworkElement element, DependencyPropertyKey key)
    {
        var property = key.DependencyProperty;
        var before = element.GetValue(property);
        var local = element.ReadLocalValue(property);

        Remember(element, property.Name, () => Unset(element, key, local));
        element.SetValue(key, true);

        return Change(element, property, before);
    }

    private static string Unset(FrameworkElement element, DependencyPropertyKey key, object local)
    {
        if (element.GetValue(key.DependencyProperty) is false)
            return AlreadyChanged;

        if (local == DependencyProperty.UnsetValue)
            element.ClearValue(key);
        else
            element.SetValue(key, local);

        return string.Empty;
    }

    private static string Disable(FrameworkElement element)
    {
        var property = UIElement.IsEnabledProperty;
        var before = element.GetValue(property);
        var original = OriginalValues.Capture(element, property);

        Remember(element, property.Name, () => Enable(element, original));
        element.SetValue(property, false);

        return Change(element, property, before);
    }

    private static string Enable(FrameworkElement element, OriginalValues.Original original)
    {
        if (element.IsEnabled)
            return AlreadyChanged;

        OriginalValues.Restore(element, UIElement.IsEnabledProperty, original);

        return string.Empty;
    }

    private static string Leave(StateTarget target, VisualState? previous)
    {
        var group = target.Group;

        if (!ReferenceEquals(group.Group.CurrentState, target.State))
            return AlreadyChanged;

        if (previous is not null)
            return group.GoTo(previous.Name) ? " -> " + previous.Name : " (VisualStateManager refused to return to " + previous.Name + ")";

        target.State.Storyboard?.Remove(group.Root);

        return " (values restored; it had no state before, so WPF still names " + target.State.Name + " as current)";
    }

    private static string Change(FrameworkElement element, DependencyProperty property, object before) =>
        property.Name + " " + ValueText.Format(before) + " -> " + ValueText.Format(element.GetValue(property));
}
