using System.ComponentModel;
using System.Diagnostics;
using ModelContextProtocol.Server;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.Server.Tools;

[McpServerToolType]
public static class AppTools
{
    private static readonly TimeSpan ReadyPoll = TimeSpan.FromMilliseconds(100);

    [McpServerTool(Name = "list_apps", ReadOnly = true), Description("Every running WPF app in this Windows session: pid, process name, main window title and whether a WpfAgentInspector agent already serves it. Use instead of tasklist / Get-Process or a screenshot of the desktop.")]
    public static Task<string> ListApps(AgentGateway gateway) =>
        ToolBoundary.RunAsync(() => Task.FromResult(Listing(gateway.Sessions)));

    [McpServerTool(Name = "attach"), Description("Attach to a running WPF app - .NET Framework 4.6.2+ or .NET 8+ - without changing it: injects the WpfAgentInspector agent if none runs yet, connects, and answers the app summary (runtime, windows, UI threads). Several agents and several apps can be attached at once. Every other tool auto-attaches, so call this only to pick an app or to see its summary.")]
    public static Task<string> Attach(AgentGateway gateway, [Description(Text.App)] string? app = null, CancellationToken cancellationToken = default) =>
        ToolBoundary.RunAsync(async () =>
        {
            var session = await gateway.Sessions.ResolveAsync(app, cancellationToken).ConfigureAwait(false);
            var summary = await session.Client.SendAsync("app_info", [], TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);

            return "attached " + session.Label + " (" + session.Mode + ")\n" + summary.Text;
        });

    [McpServerTool(Name = "launch"), Description("Start a WPF app with the WpfAgentInspector agent already inside and wait for its first window: a .NET 8+ app gets the agent through DOTNET_STARTUP_HOOKS before Main runs, so binding errors from startup are captured; a .NET Framework app is injected once its window shows. Use after building, instead of starting the exe from Bash and taking screenshots.")]
    public static Task<string> Launch(
        AgentGateway gateway,
        [Description("Path to the built .exe, or a framework-dependent .dll.")] string path,
        [Description("Command-line arguments for the app.")] string[]? args = null,
        [Description("Working directory; default is the exe's folder.")] string? workingDirectory = null,
        [Description("Seconds to wait for the first window, 5-300. Default 60.")] int timeoutSeconds = 60,
        CancellationToken cancellationToken = default) =>
        ToolBoundary.RunAsync(() => LaunchAsync(gateway.Sessions, new LaunchRequest(path, args ?? [], workingDirectory, TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 300))), cancellationToken));

    [McpServerTool(Name = "detach"), Description("Disconnect from an app. stopAgent=true also stops its agent (other connected agents lose it too); close=true asks the app to close its main window (it may save state or prompt), kill=true ends the process - close or kill an app before rebuilding it, or the build cannot overwrite its exe.")]
    public static Task<string> Detach(
        AgentGateway gateway,
        [Description(Text.App)] string? app = null,
        [Description("Stop the in-app agent as well.")] bool stopAgent = false,
        [Description("Kill the app process.")] bool kill = false,
        [Description("Close the app's main window and wait up to 10 s for it to exit; with kill=true, kill it if it does not.")] bool close = false,
        CancellationToken cancellationToken = default) =>
        ToolBoundary.RunAsync(async () =>
    {
        var session = await gateway.Sessions.ResolveAsync(app, cancellationToken).ConfigureAwait(false);

        return await gateway.Sessions.DetachAsync(session, new DetachRequest(stopAgent, kill, close), cancellationToken).ConfigureAwait(false);
    });

    private static async Task<string> LaunchAsync(SessionRegistry sessions, LaunchRequest request, CancellationToken cancellationToken)
    {
        var launched = await Launcher.StartAsync(request, sessions.Files, cancellationToken).ConfigureAwait(false);

        try
        {
            return await ConnectAsync(sessions, launched, request.Timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            if (!await launched.HasExitedAsync().ConfigureAwait(false))
                throw;

            if (Launcher.Relaunched(launched) is not { } successor)
                throw ServerErrors.AppExited(launched.Process.Id, launched.Process.ExitCode, launched.Output.Tail());

            var answer = await ConnectAsync(sessions, successor, request.Timeout, cancellationToken).ConfigureAwait(false);
            var firstLine = answer.IndexOf('\n', StringComparison.Ordinal);

            return answer.Insert(firstLine < 0 ? answer.Length : firstLine, string.Create(CultureInfo.InvariantCulture, $" - the app relaunched itself: pid {launched.Process.Id} exited with exit code {launched.Process.ExitCode}"));
        }
    }

    private static string Listing(SessionRegistry sessions)
    {
        var apps = ProcessCatalog.Running();
        var lines = apps.Select(app => app.ProcessId.ToString(CultureInfo.InvariantCulture) + " " + app.Name + (app.Title.Length > 0 ? " \"" + app.Title + "\"" : string.Empty) + State(sessions, app));

        return apps.Count.ToString(CultureInfo.InvariantCulture) + " WPF apps" + (apps.Count is 0 ? " - start one, or call launch path=<exe>" : "\n" + string.Join('\n', lines));
    }

    private static string State(SessionRegistry sessions, WpfApp app) =>
        sessions.IsAttached(app.ProcessId) ? "  attached" : app.AgentRunning ? "  agent running" : string.Empty;

    private static async Task ReadyAsync(AppSession session, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();

        while (clock.Elapsed < timeout)
        {
            var reply = await session.Client.SendAsync("ready", [], TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);

            if (reply.Succeeded && !reply.Text.EndsWith("roots=0", StringComparison.Ordinal))
                return;

            await Task.Delay(ReadyPoll, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<string> ConnectAsync(SessionRegistry sessions, LaunchedApp launched, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var processId = launched.Process.Id;

        await Launcher.WaitForAgentAsync(processId, launched.Mode.StartsWith("startup", StringComparison.Ordinal), timeout, cancellationToken).ConfigureAwait(false);

        var session = await sessions.AttachAsync(processId, cancellationToken).ConfigureAwait(false);

        await ReadyAsync(session, timeout, cancellationToken).ConfigureAwait(false);

        var summary = await session.Client.SendAsync("app_info", [], TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);

        return "launched " + session.Label + " (" + launched.Mode + ")\n" + summary.Text;
    }
}
