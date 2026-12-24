using WpfAgentInspector.Agent.Diagnostics;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class HttpLogReader
{
#if NET
    public static string Read(CommandArguments arguments)
    {
        if (HttpCapture.TurnedOff)
            throw AgentErrors.Unsupported("the app switched HttpClient diagnostics off (" + HttpCapture.Switch + "=false), so its requests cannot be read", "remove that runtimeconfig.json switch, or the " + HttpCapture.Variable + " variable, and launch the app again; trace_log filter=http reads what the app itself logs");

        if (arguments.Flag("clear"))
        {
            HttpLog.Clear();

            return "http log cleared";
        }

        var exchanges = HttpLog.Snapshot();

        return exchanges.Length is 0
            ? Texts.Invariant($"0 http requests in the last {(DateTime.UtcNow - HttpLog.SinceUtc).TotalSeconds:0.0}s")
            : LogAnswer.Render(arguments, exchanges.Select(static exchange => exchange.ToLine()), "http requests");
    }
#else
    public static string Read(CommandArguments arguments) =>
        throw AgentErrors.Unsupported("the app runs on .NET Framework, whose HttpClient writes no events the agent can read", "call trace_log filter=http for what the app itself logs, or get_datacontext for the error its view model kept; source=http answers apps on .NET 8 and later");
#endif
}
