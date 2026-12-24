using System.Windows;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record OsGesture(PointerGesture Gesture, Point From, Point To)
{
    public static OsGesture Of(object target, PointerGesture gesture, DragDestination? destination)
    {
        var element = PointerTarget.ElementOf(target);
        var from = PointerTarget.OnScreen(element);

        return new OsGesture(gesture, from, destination is null ? from : element.PointToScreen(PointerTarget.CenterOf(element) + destination.From(element)));
    }
}

internal static class OsPointer
{
    private const uint MiddleDown = 0x0020;
    private const uint MiddleUp = 0x0040;
    private const uint WheelTurn = 0x0800;
    private const int WheelNotch = 120;
    private const int DragSteps = 12;

    private static readonly TimeSpan DragPause = TimeSpan.FromMilliseconds(15);

    public static Point? Position() => NativeMethods.GetCursorPos(out var point) ? new Point(point.X, point.Y) : null;

    public static void MoveTo(Point point) => NativeMethods.SetCursorPos((int)Math.Round(point.X), (int)Math.Round(point.Y));

    public static async Task<string> SendAsync(OsGesture gesture, CancellationToken cancellationToken)
    {
        MoveTo(gesture.From);

        if (gesture.Gesture.Kind is not PointerKind.Drag)
            return Press(gesture.Gesture) + " " + Screen(gesture.From);

        await DragAsync(gesture.From, gesture.To, cancellationToken).ConfigureAwait(false);

        return "dragged " + Screen(gesture.From) + " to " + Screen(gesture.To);
    }

    private static string Press(PointerGesture gesture) => gesture.Kind switch
    {
        PointerKind.Right => Click("right", NativeMethods.MouseRightDown, NativeMethods.MouseRightUp, 1),
        PointerKind.Double => Click("double", NativeMethods.MouseLeftDown, NativeMethods.MouseLeftUp, 2),
        PointerKind.Middle => Click("middle", MiddleDown, MiddleUp, 1),
        PointerKind.Hover => "hovered, until this answer,",
        PointerKind.Wheel => Turn(gesture.Notches),
        _ => Click("left", NativeMethods.MouseLeftDown, NativeMethods.MouseLeftUp, 1),
    };

    private static string Click(string name, uint down, uint up, int times)
    {
        for (var count = 0; count < times; count++)
            OsInput.Send([OsInput.Mouse(down), OsInput.Mouse(up)]);

        return name + "-clicked";
    }

    private static string Turn(int notches)
    {
        for (var turned = 0; turned < Math.Abs(notches); turned++)
            OsInput.Send([OsInput.Mouse(WheelTurn, Math.Sign(notches) * WheelNotch)]);

        return "wheel " + notches.ToString(CultureInfo.InvariantCulture) + " at";
    }

    private static async Task DragAsync(Point from, Point to, CancellationToken cancellationToken)
    {
        OsInput.Send([OsInput.Mouse(NativeMethods.MouseLeftDown)]);

        try
        {
            for (var step = 1; step <= DragSteps; step++)
            {
                await Task.Delay(DragPause, cancellationToken).ConfigureAwait(false);
                MoveTo(from + ((to - from) * step / DragSteps));
            }

            await Task.Delay(DragPause, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            OsInput.Send([OsInput.Mouse(NativeMethods.MouseLeftUp)]);
        }
    }

    private static string Screen(Point point) => Texts.Invariant($"screen ({point.X:0},{point.Y:0})");
}
