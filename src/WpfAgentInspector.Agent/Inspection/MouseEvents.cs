using System.Reflection;
using System.Windows;
using System.Windows.Input;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class MouseEvents
{
    private static readonly MethodInfo? SetClickCount = typeof(MouseButtonEventArgs).GetProperty(nameof(MouseButtonEventArgs.ClickCount))?.GetSetMethod(nonPublic: true);

    public static void Enter(IInputElement target)
    {
        var arguments = Plain();

        arguments.RoutedEvent = Mouse.MouseEnterEvent;
        target.RaiseEvent(arguments);
    }

    public static bool Move(IInputElement target) => Raise(target, Mouse.PreviewMouseMoveEvent, Mouse.MouseMoveEvent, Plain);

    public static bool Down(IInputElement target, MouseButton button, int count) => Raise(target, Mouse.PreviewMouseDownEvent, Mouse.MouseDownEvent, () => Button(button, count));

    public static bool Up(IInputElement target, MouseButton button) => Raise(target, Mouse.PreviewMouseUpEvent, Mouse.MouseUpEvent, () => Button(button, 1));

    public static bool Wheel(IInputElement target, int delta) => Raise(target, Mouse.PreviewMouseWheelEvent, Mouse.MouseWheelEvent, () => new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta));

    private static bool Raise(IInputElement target, RoutedEvent preview, RoutedEvent main, Func<MouseEventArgs> create)
    {
        var tunnelling = create();

        tunnelling.RoutedEvent = preview;
        target.RaiseEvent(tunnelling);

        if (tunnelling.Handled)
            return true;

        var bubbling = create();

        bubbling.RoutedEvent = main;
        target.RaiseEvent(bubbling);

        return bubbling.Handled;
    }

    private static MouseEventArgs Plain() => new(Mouse.PrimaryDevice, Environment.TickCount);

    private static MouseButtonEventArgs Button(MouseButton button, int count)
    {
        var arguments = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, button);

        if (count > 1)
            (SetClickCount ?? throw AgentErrors.Unsupported("this WPF version does not let the agent raise a double click", "use mode=os")).Invoke(arguments, [count]);

        return arguments;
    }
}
