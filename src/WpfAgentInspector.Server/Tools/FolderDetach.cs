using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.Server.Tools;

internal static class FolderDetach
{
    public static Task<string> RunAsync(SessionRegistry sessions, string folder, string? app, DetachRequest request, CancellationToken cancellationToken)
    {
        if (app is { Length: > 0 } || request.Close || request.StopAgent)
            throw Refused("detach folder= takes only kill=true - it ends every process that runs from the folder, not one app", "drop app=, close= and stopAgent=, or drop folder= to detach from one app");

        return request.Kill
            ? FolderEnding.EndAsync(sessions, FolderScope.Of(folder), cancellationToken)
            : throw Refused("detach folder= ends processes, so it needs kill=true", "add kill=true to end every process whose exe is under the folder");
    }

    private static ServerException Refused(string message, string remedy) => new("InvalidArgument", message, remedy);
}
