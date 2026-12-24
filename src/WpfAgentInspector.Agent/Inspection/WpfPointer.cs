using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal static class WpfPointer
{
    private const int DragMoves = 3;
    private const string RealMouse = " with mouse events raised in the app - handlers that read the mouse position or button state see the real mouse; use mode=os for those";
    private const string Cancelled = " - the app started a drag-and-drop, which follows the real mouse, so it was cancelled; use mode=os";

    public static string Send(object target, PointerGesture gesture, DragDestination? destination) =>
        RaisedGesture.Run(() => Raise(target, gesture, destination));

    private static string Raise(object target, PointerGesture gesture, DragDestination? destination)
    {
        var element = PointerTarget.ElementOf(target);
        var source = PointerTarget.HitOf(element);

        return gesture.Kind switch
        {
            PointerKind.Right => RightClick(element, source),
            PointerKind.Hover => Hover(element, source),
            PointerKind.Wheel => Turn(element, source, gesture.Notches),
            _ when !element.IsEnabled => throw AgentErrors.Failed(Describe.Short(element) + " is disabled", "enable it first - get_property name=IsEnabled shows what disables it"),
            PointerKind.Drag when destination is not null => Drag(element, source, destination),
            PointerKind.Double => "double-clicked " + Click(element, source, MouseButton.Left, 2),
            PointerKind.Middle => "middle-clicked " + Click(element, source, MouseButton.Middle, 1),
            _ => "left-clicked " + Click(element, source, MouseButton.Left, 1),
        };
    }

    private static string Click(UIElement element, IInputElement source, MouseButton button, int times)
    {
        var isCancelled = DragDropGuard.Cancelled(element, () =>
        {
            MouseEvents.Move(source);

            for (var count = 1; count <= times; count++)
            {
                MouseEvents.Down(source, button, count);
                MouseEvents.Up(source, button);
            }
        });

        return Describe.Short(element) + (isCancelled ? Cancelled : RealMouse);
    }

    private static string RightClick(UIElement element, IInputElement source)
    {
        var isHandled = false;
        var isCancelled = DragDropGuard.Cancelled(element, () =>
        {
            MouseEvents.Move(source);
            MouseEvents.Down(source, MouseButton.Right, 1);
            isHandled = MouseEvents.Up(source, MouseButton.Right);
        });

        return "right-clicked " + Describe.Short(element) + (isCancelled ? Cancelled : isHandled ? " - the app handled the right button itself, so WPF opens no ContextMenu" : ContextMenus.Open(source));
    }

    private static string Hover(UIElement element, IInputElement source)
    {
        MouseEvents.Enter(element);
        MouseEvents.Move(source);

        return "hovered " + Describe.Short(element) + " with MouseEnter and MouseMove - IsMouseOver and tooltips follow the real mouse; force_state state=hover holds the hover look, mode=os moves the mouse";
    }

    private static string Turn(UIElement element, IInputElement source, int notches)
    {
        var viewer = PointerTarget.SelfAndAncestors(source).OfType<ScrollViewer>().FirstOrDefault(static candidate => candidate.ScrollableHeight > 0);
        var before = viewer?.VerticalOffset ?? 0;

        for (var turned = 0; turned < Math.Abs(notches); turned++)
        {
            MouseEvents.Wheel(source, Math.Sign(notches) * Mouse.MouseWheelDeltaForOneLine);
            viewer?.UpdateLayout();
        }

        return "wheel " + notches.ToString(CultureInfo.InvariantCulture) + " on " + Describe.Short(element) + (viewer is null ? " - nothing around it scrolls vertically; its MouseWheel handlers got the events" : Moved(viewer, before));
    }

    private static string Moved(ScrollViewer viewer, double before) =>
        " - " + Describe.Short(viewer) + Texts.Invariant($" vertical {before:0.#} -> {viewer.VerticalOffset:0.#} of {viewer.ScrollableHeight:0.#}");

    private static string Drag(UIElement element, IInputElement source, DragDestination destination)
    {
        var offset = destination.From(element);
        var by = Texts.Invariant($" by ({offset.X:0},{offset.Y:0})");

        if (PointerTarget.SelfAndAncestors(source).OfType<Thumb>().FirstOrDefault() is not { } thumb)
            return "dragged " + Describe.Short(element) + by + (DragDropGuard.Cancelled(element, () => PressMoveRelease(source, destination)) ? Cancelled : RealMouse);

        thumb.RaiseEvent(new DragStartedEventArgs(0, 0));
        thumb.RaiseEvent(new DragDeltaEventArgs(offset.X, offset.Y));
        thumb.RaiseEvent(new DragCompletedEventArgs(offset.X, offset.Y, canceled: false));

        return "dragged " + Describe.Short(thumb) + by + " with its DragStarted, DragDelta and DragCompleted events";
    }

    private static void PressMoveRelease(IInputElement source, DragDestination destination)
    {
        MouseEvents.Down(source, MouseButton.Left, 1);

        for (var move = 0; move < DragMoves; move++)
            MouseEvents.Move(Mouse.Captured ?? source);

        var receiver = Mouse.Captured ?? destination.Receiver(source);

        MouseEvents.Move(receiver);
        MouseEvents.Up(receiver, MouseButton.Left);
    }
}
