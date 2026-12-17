using System.Windows;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class AppInfo
{
    public static async Task<CommandResult> DescribeAsync(CommandArguments _, CancellationToken cancellationToken)
    {
        var lines = new List<string> { Header() };

        if (Application.Current is { } application)
            lines.Add(await Ui.RunAsync(application.Dispatcher, () => ApplicationLine(application), cancellationToken).ConfigureAwait(false));

        var scan = await UiRoots.ScanAsync(includeHidden: true, cancellationToken).ConfigureAwait(false);
        var roots = scan.Roots;

        lines.Add(roots.Count.ToString(CultureInfo.InvariantCulture) + " roots on " + roots.Select(static root => root.Dispatcher).Distinct().Count().ToString(CultureInfo.InvariantCulture) + " UI threads");

        foreach (var root in roots)
            lines.Add(await Ui.RunAsync(root.Dispatcher, () => Describe.Node(root.Visual) + TreeCommands.RootSuffix(root) + WindowState(root.Visual), cancellationToken).ConfigureAwait(false));

        return CommandResult.Of(string.Join("\n", lines) + scan.Note);
    }

    private static string Header()
    {
        var uptime = (int)(DateTime.UtcNow - AgentRuntime.StartedUtc).TotalSeconds;

        return Texts.Invariant($"pid={AgentRuntime.ProcessId} process={RuntimeFacts.ProcessName} runtime={RuntimeFacts.Runtime} wpf={RuntimeFacts.Wpf} agent={AgentRuntime.Version} mode={AgentRuntime.Mode} up={uptime}s");
    }

    private static string ApplicationLine(Application application)
    {
        var main = application.MainWindow is { } window ? Describe.Short(window) : "none";

        return Texts.Invariant($"application={application.GetType().FullName} shutdown={application.ShutdownMode} main={main} windows={application.Windows.Count} resources={application.Resources.Count} culture={CultureInfo.CurrentCulture.Name} ui-culture={CultureInfo.CurrentUICulture.Name}");
    }

    private static string WindowState(object root) =>
        root is Window window ? " state=" + window.WindowState + (window.IsActive ? " active" : string.Empty) : string.Empty;
}
