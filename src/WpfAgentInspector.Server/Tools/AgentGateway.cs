using WpfAgentInspector.Protocol;
using WpfAgentInspector.Server.Sessions;
using WpfAgentInspector.Server.Updates;

namespace WpfAgentInspector.Server.Tools;

public sealed class AgentGateway
{
    private static readonly TimeSpan CallDeadline = TimeSpan.FromSeconds(90);

    internal AgentGateway(SessionRegistry sessions) => Sessions = sessions;

    public SessionRegistry Sessions { get; }

    public Task<string> TextAsync(string? app, string command, ToolArguments arguments, CancellationToken cancellationToken) =>
        ToolBoundary.RunAsync(async () => (await SendAsync(app, command, arguments, cancellationToken).ConfigureAwait(false)).Text);

    internal async Task<AgentReply> SendAsync(string? app, string command, ToolArguments arguments, CancellationToken cancellationToken)
    {
        var session = await Sessions.ResolveAsync(app, cancellationToken).ConfigureAwait(false);

        try
        {
            return await session.Client.SendAsync(command, arguments.Pairs, CallDeadline, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException) when (!ProcessCatalog.IsAlive(session.ProcessId))
        {
            Sessions.Forget(session);

            throw ServerErrors.AgentLost(session.ProcessId);
        }
        catch (IOException)
        {
            Sessions.Forget(session);

            if (!ProcessCatalog.IsAlive(session.ProcessId))
                throw ServerErrors.AgentLost(session.ProcessId);

            var retried = await Sessions.AttachAsync(session.ProcessId, cancellationToken).ConfigureAwait(false);

            return await retried.Client.SendAsync(command, arguments.Pairs, CallDeadline, cancellationToken).ConfigureAwait(false);
        }
    }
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
