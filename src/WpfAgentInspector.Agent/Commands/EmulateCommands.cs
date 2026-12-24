using System.Windows;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class EmulateCommands
{
    public static void Register(CommandRouter router) => router.Add("emulate", EmulateAsync);

    private static async Task<CommandResult> EmulateAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var request = EmulateRequest.From(arguments);
        var target = await ElementSelector.ResolveOrMainAsync(arguments.Text("element"), cancellationToken).ConfigureAwait(false);
        var window = await Ui.OnAsync(target, () => WindowOf(target), cancellationToken).ConfigureAwait(false)
            ?? throw AgentErrors.Unsupported("the element is in no Window", "pass element=<a window>; app_info lists them");

        return CommandResult.Of(await Emulation.RunAsync(window, request, cancellationToken).ConfigureAwait(false));
    }

    private static Window? WindowOf(object target) => target switch
    {
        Window window => window,
        DependencyObject node => Window.GetWindow(node),
        _ => null,
    };
}
