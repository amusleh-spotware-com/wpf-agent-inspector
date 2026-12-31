using System.Diagnostics;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.Server.Tools;

internal static class LaunchConnection
{
    private static readonly TimeSpan ReadyPoll = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan LateSuccessor = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ExplainedExit = TimeSpan.FromSeconds(2);

    public static async Task<string> ConnectAsync(SessionRegistry sessions, LaunchedApp launched, LaunchRequest request, CancellationToken cancellationToken)
    {
        var processId = launched.Process.Id;
        var timeout = request.Timeout;

        await Launcher.WaitForAgentAsync(processId, launched.Mode.StartsWith("startup", StringComparison.Ordinal), timeout, cancellationToken).ConfigureAwait(false);

        var session = await AttachWithinAsync(sessions, processId, timeout, cancellationToken).ConfigureAwait(false);

        sessions.Watched.Captures(processId, launched.Output);
        await ReadyAsync(session, launched, timeout, cancellationToken).ConfigureAwait(false);

        var shown = await LaunchWait.UntilShownAsync(session, launched, request.WaitFor, timeout, cancellationToken).ConfigureAwait(false);
        var summary = await session.Client.SendAsync("app_info", [], TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);

        return "launched " + session.Label + " (" + launched.Mode + ")" + LaunchEnvironment.Describe(request.Variables) + shown + "\n" + summary.Text;
    }

    public static async Task<string?> FollowAsync(SessionRegistry sessions, LaunchedApp launched, LaunchRequest request, CancellationToken cancellationToken)
    {
        var successor = Launcher.Relaunched(launched) ?? (await launched.HasExitedAsync().ConfigureAwait(false) ? await Launcher.SuccessorAsync(launched, SuccessorWindow(launched, request.Timeout), cancellationToken).ConfigureAwait(false) : null);

        if (successor is null && !launched.Process.HasExited)
            return null;

        var follow = successor ?? throw ServerErrors.AppExited(launched.Process.Id, launched.Process.ExitCode, launched.Output.Tail());

        await sessions.ForgetAsync(launched.Process.Id).ConfigureAwait(false);

        var answer = await ConnectAsync(sessions, follow, request, cancellationToken).ConfigureAwait(false);
        var firstLine = answer.IndexOf('\n', StringComparison.Ordinal);

        return answer.Insert(firstLine < 0 ? answer.Length : firstLine, RelaunchNote(launched.Process));
    }

    private static async Task ReadyAsync(AppSession session, LaunchedApp launched, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();

        while (clock.Elapsed < timeout)
        {
            var reply = await session.Client.SendAsync("ready", [], TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);

            if (reply.Succeeded && !reply.Text.EndsWith("roots=0", StringComparison.Ordinal))
                return;

            if (Launcher.HasSuccessor(launched))
                throw ServerErrors.Launch("pid " + launched.Process.Id.ToString(CultureInfo.InvariantCulture) + " started a new process of the app instead of showing a window", "none - launch follows the new process");

            await Task.Delay(ReadyPoll, cancellationToken).ConfigureAwait(false);
        }
    }

    private static TimeSpan SuccessorWindow(LaunchedApp launched, TimeSpan timeout) => launched switch
    {
        { ImagePath: null } => TimeSpan.Zero,
        _ when launched.Process.ExitCode != 0 && launched.Output.Tail().Length > 0 => ExplainedExit,
        _ => LateSuccessor < timeout ? LateSuccessor : timeout,
    };

    private static string RelaunchNote(Process first) => first.HasExited
        ? string.Create(CultureInfo.InvariantCulture, $" - the app relaunched itself: pid {first.Id} exited with exit code {first.ExitCode}")
        : string.Create(CultureInfo.InvariantCulture, $" - the app relaunched itself: pid {first.Id} handed over to this process and is still exiting");

    private static async Task<AppSession> AttachWithinAsync(SessionRegistry sessions, int processId, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();

        while (true)
        {
            try
            {
                return await sessions.AttachAsync(processId, cancellationToken).ConfigureAwait(false);
            }
            catch (TimeoutException) when (clock.Elapsed < timeout && ProcessCatalog.IsAlive(processId))
            {
                await Task.Delay(ReadyPoll, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
