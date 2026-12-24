using WpfAgentInspector.Agent.Diagnostics;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Commands;

internal static class LogCommands
{
    public static void Register(CommandRouter router) => router.Add("trace_log", ReadAsync);

    private static Task<CommandResult> ReadAsync(CommandArguments arguments, CancellationToken cancellationToken) =>
        CommandResult.Done(arguments.Text("source") switch
        {
            null or "" or "all" => ReadTrace(arguments),
            "http" => HttpLogReader.Read(arguments),
            var other => throw AgentErrors.Invalid("source", other, "all or http"),
        });

    private static string ReadTrace(CommandArguments arguments)
    {
        if (arguments.Flag("clear"))
        {
            TraceLog.Clear();

            return "trace log cleared";
        }

        return LogAnswer.Render(arguments, TraceLog.Snapshot().Select(static entry => new LogLine(entry.Sequence, entry.Utc, entry.Text, entry.Text)), "trace lines");
    }
}
