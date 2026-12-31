using System.Windows;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class EmulateCommands
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    public static void Register(CommandRouter router) => router.Add("emulate", EmulateAsync);

    private static async Task<CommandResult> EmulateAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var request = EmulateRequest.From(arguments);
        var selector = arguments.Text("element");

        return CommandResult.Of(request is { Reset: true, HasSettings: false }
            ? await ResetAsync(selector, cancellationToken).ConfigureAwait(false)
            : await Emulation.RunAsync(await WindowAsync(selector, cancellationToken).ConfigureAwait(false), request, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<string> ResetAsync(string? selector, CancellationToken cancellationToken) =>
        await Emulation.ResetAsync(cancellationToken).ConfigureAwait(false) is { } notes
            ? "reset, every emulated value is back to its original" + await ShownAsync(selector, cancellationToken).ConfigureAwait(false) + notes
            : "nothing is emulated";

    private static async Task<string> ShownAsync(string? selector, CancellationToken cancellationToken)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        patience.CancelAfter(Patience);

        try
        {
            var window = await WindowAsync(selector, patience.Token).ConfigureAwait(false);

            return ": " + await Ui.OnAsync(window, () => Describe.Node(window), patience.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            return string.Empty;
        }
    }

    private static async Task<Window> WindowAsync(string? selector, CancellationToken cancellationToken)
    {
        var target = await ElementSelector.ResolveOrMainAsync(selector, cancellationToken).ConfigureAwait(false);

        return await Ui.OnAsync(target, () => WindowOf(target), cancellationToken).ConfigureAwait(false)
            ?? throw AgentErrors.Unsupported("the element is in no Window", "pass element=<a window>; app_info lists them");
    }

    private static Window? WindowOf(object target) => target switch
    {
        Window window => window,
        DependencyObject node => Window.GetWindow(node),
        _ => null,
    };
}
