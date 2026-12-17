using System.Windows;
using System.Windows.Input;
using WpfLens.Agent.Hosting;

namespace WpfLens.Agent.Inspection;

internal static class WpfInput
{
    public static string Type(IInputElement target, string text)
    {
        TextCompositionManager.StartComposition(new TextComposition(InputManager.Current, target, text));

        return "typed " + text.Length.ToString(CultureInfo.InvariantCulture) + " chars";
    }

    public static string Press(IInputElement target, KeyChord chord)
    {
        if (chord.Modifiers is not ModifierKeys.None)
            return Gesture(target, chord) ?? chord + " matched no key binding (wpf mode cannot hold modifiers down - use mode=os)";

        Raise(target, chord.Key, Keyboard.PreviewKeyDownEvent);
        Raise(target, chord.Key, Keyboard.PreviewKeyUpEvent);

        return "pressed " + chord;
    }

    private static void Raise(IInputElement target, Key key, RoutedEvent routedEvent)
    {
        var source = target is DependencyObject dependency ? PresentationSource.FromDependencyObject(dependency) : null;

        if (source is null)
            throw AgentErrors.Failed("the focused element is not connected to a window", "focus an element inside a visible window first");

        var arguments = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = routedEvent };

        InputManager.Current.ProcessInput(arguments);
    }

    private static string? Gesture(IInputElement target, KeyChord chord)
    {
        for (var current = target as DependencyObject; current is not null; current = TreeChildren.Parent(current))
        {
            if (current is UIElement element && Matching(element.InputBindings, chord) is { } binding)
                return Execute(binding, target, chord);
        }

        return null;
    }

    private static InputBinding? Matching(InputBindingCollection bindings, KeyChord chord) =>
        bindings.OfType<InputBinding>().FirstOrDefault(binding => binding.Gesture is KeyGesture gesture && gesture.Key == chord.Key && gesture.Modifiers == chord.Modifiers);

    private static string Execute(InputBinding binding, IInputElement target, KeyChord chord)
    {
        var command = binding.Command ?? throw AgentErrors.Failed(chord + " is bound to no command", "bind a command to the gesture");
        var commandTarget = binding.CommandTarget ?? target;

        if (command is RoutedCommand routed)
            routed.Execute(binding.CommandParameter, commandTarget);
        else
            command.Execute(binding.CommandParameter);

        return "pressed " + chord + " -> executed its key binding command " + CommandName(command);
    }

    private static string CommandName(ICommand command) => command is RoutedCommand routed ? routed.Name : command.GetType().Name;
}
