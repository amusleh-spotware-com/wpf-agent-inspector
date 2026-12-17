using System.Diagnostics;
using System.Reflection;
using WpfLens.Agent.Commands;
using WpfLens.Agent.Diagnostics;
using WpfLens.Protocol;

namespace WpfLens.Agent.Hosting;

internal static class AgentRuntime
{
    public const int Started = 0;
    public const int AlreadyRunning = 1;
    public const int ServedByAnotherCopy = 2;

    private static int state;
    private static EventWaitHandle? ownership;
    private static PipeHost? host;

    public static string Mode { get; private set; } = "injected";

    public static DateTime StartedUtc { get; private set; }

    public static string Version { get; } = typeof(AgentRuntime).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    public static int ProcessId { get; } = CurrentProcessId();

    public static int Start(string argument)
    {
        if (Interlocked.Exchange(ref state, 1) is 1)
            return AlreadyRunning;

        ownership = new EventWaitHandle(false, EventResetMode.ManualReset, ProtocolInfo.OwnershipName(ProcessId), out var created);

        if (!created)
            return ServedByAnotherCopy;

        Mode = argument.Length is 0 ? "injected" : argument;
        StartedUtc = DateTime.UtcNow;
        TraceLog.Install();
        host = PipeHost.Start(ProtocolInfo.PipeName(ProcessId), CommandRouter.Create());

        return Started;
    }

    public static void Stop()
    {
        host?.Stop();
        TraceLog.Uninstall();
        EventTrace.Disable();
    }

    private static int CurrentProcessId()
    {
#if NET
        return Environment.ProcessId;
#else
        using var process = Process.GetCurrentProcess();

        return process.Id;
#endif
    }
}
