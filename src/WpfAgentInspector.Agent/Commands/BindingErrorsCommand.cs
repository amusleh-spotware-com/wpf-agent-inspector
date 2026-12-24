using WpfAgentInspector.Agent.Diagnostics;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class BindingErrorsCommand
{
    private const int DefaultLines = 30;
    private const int MostLines = 2000;
    private const string ErrorMark = "System.Windows.Data Error";

    public static async Task<CommandResult> RunAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var verbose = arguments.Flag("verbose");
        var max = verbose ? int.MaxValue : arguments.Integer("max", DefaultLines, 1, MostLines);
        var live = new List<BrokenBinding>();

        foreach (var root in await UiRoots.AllAsync(includeHidden: true, cancellationToken).ConfigureAwait(false))
            live.AddRange(await Ui.RunAsync(root.Dispatcher, () => BrokenBindings.Under(root.Visual), cancellationToken).ConfigureAwait(false));

        var traced = TraceFold.Distinct(TraceLog.Snapshot().Where(static entry => TextScan.ContainsOrdinal(entry.Text, ErrorMark)));

        return CommandResult.Of(new BindingErrorsAnswer(live, traced, verbose, max).Render());
    }
}
