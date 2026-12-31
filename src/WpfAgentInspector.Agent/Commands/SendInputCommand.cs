using System.Windows;
using System.Windows.Input;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class SendInputCommand
{
    private static readonly TimeSpan OsInputLatency = TimeSpan.FromMilliseconds(80);

    public static async Task<CommandResult> SendAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var isOs = string.Equals(arguments.Text("mode"), "os", StringComparison.OrdinalIgnoreCase);
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);
        var request = await InputRequest.ReadAsync(arguments, isOs, cancellationToken).ConfigureAwait(false);
        var before = await ActionEffect.BeforeAsync(target, arguments.Flag("diff"), cancellationToken).ConfigureAwait(false);

        return CommandResult.Of(isOs
            ? await OsAsync(target, request, before, cancellationToken).ConfigureAwait(false)
            : await WpfAsync(target, request, before, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<string> WpfAsync(object target, InputRequest request, ActionEffect before, CancellationToken cancellationToken)
    {
        var cover = await MouseCover.NoteAsync(target, request.Gesture is not null, cancellationToken).ConfigureAwait(false);

        if (await Ui.WatchAsync(target, () => SendWpf(target, request), ModalDialogs.AnyOpen, cancellationToken).ConfigureAwait(false) is not { } steps)
            return "input" + InputCommands.ModalNote + cover;

        await Ui.SettleAsync(InputCommands.DispatcherOf(target), cancellationToken).ConfigureAwait(false);

        return await AnswerAsync(target, string.Join("; ", steps) + " (wpf)" + cover, before, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<string> OsAsync(object target, InputRequest request, ActionEffect before, CancellationToken cancellationToken)
    {
        var cursor = request.Gesture is null ? null : OsPointer.Position();

        try
        {
            var steps = await SendOsAsync(target, request, cancellationToken).ConfigureAwait(false);

            await Ui.SettleAfterAsync(InputCommands.DispatcherOf(target), OsInputLatency, cancellationToken).ConfigureAwait(false);

            return await AnswerAsync(target, string.Join("; ", steps) + " (os)", before, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (cursor is { } place)
                OsPointer.MoveTo(place);
        }
    }

    private static async Task<string> AnswerAsync(object target, string done, ActionEffect before, CancellationToken cancellationToken)
    {
        var focused = await Ui.OnAsync(target, static () => Keyboard.FocusedElement is { } element ? Describe.Node(element) : "nothing", cancellationToken).ConfigureAwait(false);

        return done + "\nfocus: " + focused + await InputCommands.EffectAsync(before, cancellationToken).ConfigureAwait(false);
    }

    private static List<string> SendWpf(object target, InputRequest request)
    {
        var steps = new List<string>();
        var focuses = request is { HasElement: true, Gesture: null or { Kind: PointerKind.Left } };

        if (focuses)
            InputCommands.Focus(target);

        if (request.Gesture is { } gesture)
            steps.Add(gesture.Kind is PointerKind.Left && Patterns.CanClick(target) ? Patterns.Apply(target, "click", null) : WpfPointer.Send(target, gesture, request.Destination));

        if (request.Types)
            steps.AddRange(TypeWpf((focuses ? target as IInputElement : Keyboard.FocusedElement ?? target as IInputElement) ?? throw AgentErrors.Failed("nothing has keyboard focus", "pass element= to focus first"), request));

        return steps;
    }

    private static IEnumerable<string> TypeWpf(IInputElement input, InputRequest request)
    {
        if (request.Text is { Length: > 0 } text)
            yield return WpfInput.Type(input, text);

        foreach (var chord in request.Keys is { } keys ? KeyChord.ParseAll(keys) : [])
            yield return WpfInput.Press(input, chord);
    }

    private static async Task<List<string>> SendOsAsync(object target, InputRequest request, CancellationToken cancellationToken)
    {
        var steps = new List<string>();

        if (await Ui.OnAsync(target, () => PrepareOs(target, request), cancellationToken).ConfigureAwait(false) is { } gesture)
            steps.Add(await OsPointer.SendAsync(gesture, cancellationToken).ConfigureAwait(false));

        if (request.Text is { Length: > 0 } text)
            steps.Add(OsInput.Type(text));

        foreach (var chord in request.Keys is { } keys ? KeyChord.ParseAll(keys) : [])
            steps.Add(OsInput.Press(chord));

        return steps;
    }

    private static OsGesture? PrepareOs(object target, InputRequest request)
    {
        OsInput.Activate(target);

        if (request.Gesture is { } gesture)
            return OsGesture.Of(target, gesture, request.Destination);

        if (request.HasElement)
            InputCommands.Focus(target);

        return null;
    }
}
