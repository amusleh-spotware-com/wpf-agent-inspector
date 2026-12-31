using System.Collections.Concurrent;
using System.Diagnostics;
using WpfAgentInspector.Boot;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.Server.Sessions;

public sealed class SessionRegistry : IAsyncDisposable
{
    private static readonly TimeSpan ConnectDeadline = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan HelloDeadline = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<int, AppSession> sessions = new();
    private readonly SemaphoreSlim attachGate = new(1, 1);

    internal SessionRegistry(AgentFiles files) => Files = files;

    internal AgentFiles Files { get; }

    internal WatchedApps Watched { get; } = new(TimeProvider.System);

    internal IReadOnlyCollection<AppSession> All => [.. sessions.Values.Where(static session => session.Client.IsConnected)];

    internal bool IsAttached(int processId) => sessions.TryGetValue(processId, out var session) && session.Client.IsConnected;

    internal async Task<AppSession> ResolveAsync(string? app, CancellationToken cancellationToken) =>
        await AttachAsync(Choose(app), cancellationToken).ConfigureAwait(false);

    internal async Task<AppSession> AttachAsync(int processId, CancellationToken cancellationToken)
    {
        if (Live(processId) is { } existing)
            return existing;

        await attachGate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return Live(processId) ?? await ConnectAsync(processId, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            attachGate.Release();
        }
    }

    internal async Task<string> DetachAsync(AppSession session, DetachRequest request, CancellationToken cancellationToken)
    {
        var stopped = request.StopAgent ? await StopAgentAsync(session, cancellationToken).ConfigureAwait(false) : null;

        sessions.TryRemove(session.ProcessId, out _);
        await session.Client.DisposeAsync().ConfigureAwait(false);

        if (request.EndingCall is { } ending)
            Watched.Sent(session.ProcessId, ending);
        else
            Watched.Forget(session.ProcessId);

        if (request.EndingCall is not null && Process.TryGetProcessById(session.ProcessId, out var process))
        {
            using (process)
                return await AppEnding.EndAsync(process, session.Label, request, cancellationToken).ConfigureAwait(false);
        }

        return "detached from " + session.Label + (stopped is null ? " - the agent keeps serving other clients" : " - " + stopped);
    }

    internal async Task ForgetAsync(int processId)
    {
        if (sessions.TryRemove(processId, out var session))
            await session.Client.DisposeAsync().ConfigureAwait(false);
    }

    internal void Forget(AppSession session) => sessions.TryRemove(new KeyValuePair<int, AppSession>(session.ProcessId, session));

    public async ValueTask DisposeAsync()
    {
        foreach (var session in sessions.Values)
            await session.Client.DisposeAsync().ConfigureAwait(false);

        sessions.Clear();
        Watched.Dispose();
        attachGate.Dispose();
    }

    private AppSession? Live(int processId) =>
        sessions.TryGetValue(processId, out var session) && session.Client.IsConnected ? session : null;

    internal int ProcessIdOf(string? app) => Choose(app);

    private int Choose(string? app)
    {
        if (app is { Length: > 0 })
            return int.TryParse(app, NumberStyles.None, CultureInfo.InvariantCulture, out var processId) ? processId : Match(app);

        var live = All;

        if (live.Count is 1)
            return live.First().ProcessId;

        var running = ProcessCatalog.Running();

        return running.Count switch
        {
            0 => Watched.Latest(null) ?? throw ServerErrors.NoApp(),
            1 => running[0].ProcessId,
            _ => throw ServerErrors.AmbiguousApp(null, running.Select(Describe)),
        };
    }

    private int Match(string app)
    {
        var running = ProcessCatalog.Running();
        var named = running.Where(candidate => Names(candidate.Name, app)).ToList();
        var matches = named.Count > 0 ? named : [.. running.Where(candidate => candidate.Title.Contains(app, StringComparison.OrdinalIgnoreCase))];

        return matches.Count switch
        {
            0 => Watched.Latest(app) ?? throw ServerErrors.AppNotFound(app, running.Select(Describe)),
            1 => matches[0].ProcessId,
            _ => throw ServerErrors.AmbiguousApp(app, matches.Select(Describe)),
        };
    }

    internal static bool Names(string name, string app) =>
        name.Equals(app, StringComparison.OrdinalIgnoreCase)
        || (app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && name.Equals(app[..^4], StringComparison.OrdinalIgnoreCase));

    private static string Describe(WpfApp app) =>
        app.ProcessId.ToString(CultureInfo.InvariantCulture) + " " + app.Name + (app.Title.Length > 0 ? " \"" + app.Title + "\"" : string.Empty);

    private async Task<AppSession> ConnectAsync(int processId, CancellationToken cancellationToken)
    {
        var name = ProcessCatalog.NameOf(processId) ?? throw await Watched.NotRunningAsync(processId, cancellationToken).ConfigureAwait(false);
        var mode = AgentPipe.Exists(processId) ? "agent already running" : await InjectAsync(processId, name, cancellationToken).ConfigureAwait(false);
        var client = await AgentClient.ConnectAsync(processId, ConnectDeadline, cancellationToken).ConfigureAwait(false);
        var hello = await HelloAsync(processId, client, cancellationToken).ConfigureAwait(false);
        var session = new AppSession(processId, name, client, hello, mode);

        if (sessions.TryGetValue(processId, out var stale))
            await stale.Client.DisposeAsync().ConfigureAwait(false);

        sessions[processId] = session;
        Watched.Watch(processId, name);

        return session;
    }

    private static async Task<string> HelloAsync(int processId, AgentClient client, CancellationToken cancellationToken)
    {
        try
        {
            var hello = await client.SendAsync("hello", [], HelloDeadline, cancellationToken).ConfigureAwait(false);

            return hello.Text.Contains("protocol=" + ProtocolInfo.Version.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                ? hello.Text
                : throw ServerErrors.AttachFailed("pid " + processId.ToString(CultureInfo.InvariantCulture) + " runs an agent of another protocol: " + hello.Text, "restart the app so the current agent loads");
        }
        catch
        {
            await client.DisposeAsync().ConfigureAwait(false);

            throw;
        }
    }

    private async Task<string> InjectAsync(int processId, string name, CancellationToken cancellationToken)
    {
        var target = TargetProcess.Inspect(processId, name, string.Empty);

        if (!target.IsWpf)
            throw Refusal(target, ProcessCatalog.IsAlive(processId));

        var code = await Injector.InjectAsync(target, Files, cancellationToken).ConfigureAwait(false);

        if (code is ProtocolInfo.StartFailed)
            throw ServerErrors.AttachFailed("the agent loaded into pid " + processId.ToString(CultureInfo.InvariantCulture) + " but could not start; the app keeps running", "retry once the app has finished starting, or start it with launch");

        return BootCodes.IsFailure(code)
            ? throw ServerErrors.AttachFailed(BootCodes.Describe(code) + " (pid " + processId.ToString(CultureInfo.InvariantCulture) + ", " + target.RuntimeText + ", " + target.Rid + ")", "details are in " + Files.LogPath() + "; apps WpfAgentInspector cannot inject can still be started with launch")
            : "injected the agent into " + target.RuntimeText + " " + target.Rid;
    }

    private static async Task<string?> StopAgentAsync(AppSession session, CancellationToken cancellationToken)
    {
        try
        {
            return (await session.Client.SendAsync("shutdown", [], HelloDeadline, cancellationToken).ConfigureAwait(false)).Text;
        }
        catch (Exception exception) when (exception is IOException or TimeoutException)
        {
            return "the agent did not answer the stop request";
        }
    }

    internal static ServerException Refusal(TargetProcess target, bool alive) => target switch
    {
        { Modules.Count: 0 } when !alive => ServerErrors.AttachFailed("pid " + target.ProcessId.ToString(CultureInfo.InvariantCulture) + " (" + target.Name + ") exited while WpfAgentInspector inspected it", "call list_apps for the running WPF apps"),
        { Modules.Count: 0 } => ServerErrors.AttachFailed("cannot read the modules of pid " + target.ProcessId.ToString(CultureInfo.InvariantCulture) + " (" + target.Name + "): access denied - the app runs at a higher integrity level (elevated) than this WpfAgentInspector, or it is still starting", "retry once its window shows; for an elevated app run WpfAgentInspector at the same level: in a VM, wpf-agent-inspector guest --run-level highest; on a desktop, start the app without elevation"),
        _ => ServerErrors.NotWpf(target),
    };
}
