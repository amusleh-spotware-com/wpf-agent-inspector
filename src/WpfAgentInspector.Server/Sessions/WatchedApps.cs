using Microsoft.Win32.SafeHandles;
using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.Server.Sessions;

internal sealed class WatchedApps(TimeProvider clock) : IDisposable
{
    public const int Capacity = 16;

    private const string StartAgain = "start it again with launch path=<exe>, which keeps its last output, or call list_apps for the running WPF apps";

    private const int ExitTimePolls = 50;

    private static readonly TimeSpan ExitTimePoll = TimeSpan.FromMilliseconds(20);

    private readonly Lock gate = new();
    private readonly OrderedDictionary<int, Watched> apps = [];

    public void Watch(int processId, string name)
    {
        lock (gate)
        {
            if (apps.ContainsKey(processId))
                return;

            apps.Add(processId, new Watched(processId, name, clock.GetUtcNow()));

            if (apps.Count > Capacity)
                Remove(apps.GetAt(0).Key);
        }
    }

    public void Sent(int processId, string call)
    {
        lock (gate)
        {
            if (apps.TryGetValue(processId, out var app))
                apps[processId] = app with { LastCall = new SentCall(call, clock.GetUtcNow()) };
        }
    }

    public void Captures(int processId, LaunchOutput output)
    {
        lock (gate)
        {
            if (apps.TryGetValue(processId, out var app))
                apps[processId] = app with { Output = output };
        }
    }

    public int? Latest(string? app)
    {
        lock (gate)
            return apps.Values.LastOrDefault(watched => app is null || SessionRegistry.Names(watched.Name, app))?.ProcessId;
    }

    public void Forget(int processId)
    {
        lock (gate)
            Remove(processId);
    }

    public async Task<ServerException> NotRunningAsync(int processId, CancellationToken cancellationToken) => await ExitOfAsync(processId, cancellationToken).ConfigureAwait(false) is { } exit
        ? ServerErrors.AttachFailed(exit.Describe(null), StartAgain)
        : ServerErrors.AttachFailed(PidText(processId) + " is not running", "call list_apps for the running WPF apps");

    public async Task<ServerException> LostAsync(int processId, string? unanswered, CancellationToken cancellationToken) => await ExitOfAsync(processId, cancellationToken).ConfigureAwait(false) is { } exit
        ? new ServerException(ServerErrors.LostCode, exit.Describe(unanswered), StartAgain)
        : ServerErrors.AgentLost(processId);

    public void Dispose()
    {
        lock (gate)
        {
            foreach (var app in apps.Values)
                app.Process.Dispose();

            apps.Clear();
        }
    }

    private async Task<AppExit?> ExitOfAsync(int processId, CancellationToken cancellationToken)
    {
        for (var poll = 0; poll < ExitTimePolls && ExitOf(processId) is { End.At: null }; poll++)
            await Task.Delay(ExitTimePoll, cancellationToken).ConfigureAwait(false);

        return ExitOf(processId);
    }

    private AppExit? ExitOf(int processId)
    {
        lock (gate)
        {
            return apps.TryGetValue(processId, out var app) && !app.Process.IsInvalid
                ? new AppExit(PidText(processId) + " (" + app.Name + ")", ProcessEnd.Read(app.Process), app.AttachedAt, app.LastCall, app.Output?.Tail() ?? string.Empty)
                : null;
        }
    }

    private void Remove(int processId)
    {
        if (apps.Remove(processId, out var app))
            app.Process.Dispose();
    }

    private static string PidText(int processId) => "pid " + processId.ToString(CultureInfo.InvariantCulture);

    private sealed record Watched(int ProcessId, string Name, DateTimeOffset AttachedAt)
    {
        public SafeProcessHandle Process { get; } = Win32.OpenProcess(Win32.LimitedQueryAccess, false, ProcessId);

        public SentCall? LastCall { get; init; }

        public LaunchOutput? Output { get; init; }
    }
}
