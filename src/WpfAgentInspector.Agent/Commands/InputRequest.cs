using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal sealed record InputRequest(string? Text, string? Keys, PointerGesture? Gesture, DragDestination? Destination, bool HasElement)
{
    public bool Types => Text is not null || Keys is not null;

    public static async Task<InputRequest> ReadAsync(CommandArguments arguments, bool isOs, CancellationToken cancellationToken)
    {
        var request = new InputRequest(arguments.Text("text"), arguments.Text("keys"), PointerGesture.Parse(arguments), null, arguments.Text("element") is { Length: > 0 });

        if (request is { Types: false, Gesture: null })
            throw AgentErrors.Failed("send_input needs text=, keys= or click=, wheel= or dragTo=", "pass what to type, which keys to press, or a mouse gesture");

        if (request is { HasElement: false, Gesture: { } gesture } && gesture.NeedsElement(isOs))
            throw AgentErrors.Failed("the mouse gesture needs element=", "pass element= with the element to press");

        return request.Gesture is { Kind: PointerKind.Drag, DragTo: var destination }
            ? request with { Destination = await DragDestination.ReadAsync(destination, cancellationToken).ConfigureAwait(false) }
            : request;
    }
}
