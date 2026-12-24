using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal enum PointerKind
{
    Left,
    Right,
    Double,
    Middle,
    Hover,
    Wheel,
    Drag,
}

internal sealed record PointerGesture(PointerKind Kind, int Notches = 0, string DragTo = "")
{
    private const int MaxNotches = 50;

    public static PointerGesture? Parse(CommandArguments arguments)
    {
        PointerGesture?[] asked = [Click(arguments.Text("click")), Wheel(arguments.Integer("wheel", 0, -MaxNotches, MaxNotches)), Drag(arguments.Text("dragTo"))];
        var gestures = asked.OfType<PointerGesture>().ToList();

        return gestures.Count > 1
            ? throw AgentErrors.Failed("send_input does one mouse gesture per call", "send click=, wheel= and dragTo= in separate calls")
            : gestures.FirstOrDefault();
    }

    public bool NeedsElement(bool isOs) => Kind is PointerKind.Drag || (!isOs && Kind is not PointerKind.Wheel);

    private static PointerGesture? Click(string? text) => text is not { Length: > 0 } ? null : new PointerGesture(Tokens.Normalize(text) switch
    {
        "left" => PointerKind.Left,
        "right" => PointerKind.Right,
        "double" => PointerKind.Double,
        "middle" => PointerKind.Middle,
        "hover" => PointerKind.Hover,
        _ => throw AgentErrors.Invalid("click", text, "left, right, double, middle or hover"),
    });

    private static PointerGesture? Wheel(int notches) => notches is 0 ? null : new PointerGesture(PointerKind.Wheel, notches);

    private static PointerGesture? Drag(string? destination) => destination is { Length: > 0 } ? new PointerGesture(PointerKind.Drag, DragTo: destination) : null;
}
