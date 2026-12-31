using WpfAgentInspector.Protocol;
using WpfAgentInspector.Server.Recording;
using WpfAgentInspector.Server.Sessions;
using WpfAgentInspector.Server.Updates;

namespace WpfAgentInspector.Server.Tools;

public sealed class AgentGateway
{
    private const string StableSelector = "stable_selector";

    internal AgentGateway(SessionRegistry sessions) => Sessions = sessions;

    public SessionRegistry Sessions { get; }

    internal Recordings Recordings { get; } = new();

    public Task<string> TextAsync(string? app, string command, ToolArguments arguments, CancellationToken cancellationToken) =>
        ToolBoundary.RunAsync(async () => (await SendAsync(app, command, arguments, cancellationToken).ConfigureAwait(false)).Text);

    internal async Task<AgentReply> SendAsync(string? app, string command, ToolArguments arguments, CancellationToken cancellationToken)
    {
        var session = await Sessions.ResolveAsync(app, cancellationToken).ConfigureAwait(false);

        return Recordings.Running(session.ProcessId) is { } recording
            ? await SendRecordedAsync(recording, session, new RecordedStep(command, arguments.Pairs, null), cancellationToken).ConfigureAwait(false)
            : await DeliverAsync(session, command, arguments, cancellationToken).ConfigureAwait(false);
    }

    internal Task<AgentReply> SendStepAsync(AppSession session, RecordedStep step, CancellationToken cancellationToken) =>
        DeliverAsync(session, step.Tool, step.Arguments.Aggregate(new ToolArguments(), static (arguments, pair) => arguments.Add(pair.Key, pair.Value)), cancellationToken);

    private async Task<AgentReply> DeliverAsync(AppSession session, string command, ToolArguments arguments, CancellationToken cancellationToken)
    {
        var call = SentCall.Describe(command, arguments.Pairs);

        if (command is not StableSelector)
            Sessions.Watched.Sent(session.ProcessId, call);

        try
        {
            return await session.Client.SendAsync(command, arguments.Pairs, CallDeadline.For(arguments), cancellationToken).ConfigureAwait(false);
        }
        catch (ServerException lost) when (lost.Code is ServerErrors.LostCode)
        {
            throw await VanishedApp.LostAsync(Sessions, session.ProcessId, call, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException) when (!ProcessCatalog.IsAlive(session.ProcessId))
        {
            Sessions.Forget(session);

            throw await Sessions.Watched.LostAsync(session.ProcessId, call, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            Sessions.Forget(session);

            return await ResendAsync(session.ProcessId, command, arguments, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<AgentReply> ResendAsync(int processId, string command, ToolArguments arguments, CancellationToken cancellationToken)
    {
        if (!ProcessCatalog.IsAlive(processId))
            throw await Sessions.Watched.LostAsync(processId, null, cancellationToken).ConfigureAwait(false);

        var retried = await Sessions.AttachAsync(processId, cancellationToken).ConfigureAwait(false);

        return await retried.Client.SendAsync(command, arguments.Pairs, CallDeadline.For(arguments), cancellationToken).ConfigureAwait(false);
    }

    private async Task<AgentReply> SendRecordedAsync(AppRecording recording, AppSession session, RecordedStep call, CancellationToken cancellationToken)
    {
        var records = StepBuilder.Records(call);
        var target = records && StepBuilder.NeedsTarget(call) ? await TargetAsync(session, call, cancellationToken).ConfigureAwait(false) : ElementTarget.Plain;
        var reply = await SendStepAsync(session, call, cancellationToken).ConfigureAwait(false);

        if (records && StepBuilder.Succeeded(reply))
            recording.Add(StepBuilder.Build(call, target));

        return reply;
    }

    private async Task<ElementTarget> TargetAsync(AppSession session, RecordedStep call, CancellationToken cancellationToken) =>
        ElementTarget.Parse(await DeliverAsync(session, StableSelector, new ToolArguments().Add("element", call.Argument("element")), cancellationToken).ConfigureAwait(false));
}

internal static class ToolBoundary
{
    public static async Task<string> RunAsync(Func<Task<string>> work)
    {
        try
        {
            return UpdateBanner.Append(await work().ConfigureAwait(false));
        }
        catch (ServerException exception)
        {
            return exception.Render();
        }
        catch (TimeoutException exception)
        {
            return "ERROR Timeout: " + exception.Message + "\nremedy: the app's UI thread may be blocked or the app is still starting; retry, or call app_info to see its state";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return "ERROR " + exception.GetType().Name + ": " + exception.Message + "\nremedy: call list_apps and attach again";
        }
    }
}
