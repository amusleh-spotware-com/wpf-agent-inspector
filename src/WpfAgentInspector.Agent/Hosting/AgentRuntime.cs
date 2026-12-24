using System.Reflection;
using WpfAgentInspector.Agent.Diagnostics;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.Agent.Hosting;

internal static class AgentRuntime
{
    public const int Started = 0;
    public const int AlreadyRunning = 1;
    public const int ServedByAnotherCopy = 2;

#if NET9_0_OR_GREATER
    private static readonly Lock Gate = new();
#else
    private static readonly object Gate = new();
#endif
    private static EventWaitHandle? ownership;
    private static PipeHost? host;

    public static string Mode { get; private set; } = "injected";

    public static DateTime StartedUtc { get; private set; }

    public static string Version { get; } = typeof(AgentRuntime).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    public static int ProcessId { get; } = CurrentProcessId();

    public static int Start(string argument)
    {
        lock (Gate)
        {
            if (host is not null)
                return AlreadyRunning;

            var claimed = new EventWaitHandle(false, EventResetMode.ManualReset, ProtocolInfo.OwnershipName(ProcessId), out var created);

            if (!created)
            {
                claimed.Dispose();

                return ServedByAnotherCopy;
            }

            ownership = claimed;

            return Launch(argument);
        }
    }

    private static int Launch(string argument)
    {
        try
        {
            Mode = argument.Length is 0 ? "injected" : argument;
            StartedUtc = DateTime.UtcNow;
            InstallDiagnostics();
            host = PipeHost.Start(ProtocolInfo.PipeName(ProcessId), CommandRouter.Create());

            return Started;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            host = null;
            ownership?.Dispose();
            ownership = null;

            return ProtocolInfo.StartFailed;
        }
    }

    private static void InstallDiagnostics()
    {
        TraceLog.Install();
        ExceptionLog.Install();
#if NET
        HttpCapture.Install();
#endif
    }

    public static void Stop()
    {
        lock (Gate)
        {
            host?.Stop();
            host = null;
            ownership?.Dispose();
            ownership = null;
#if NET
            HttpCapture.Uninstall();
#endif
            ExceptionLog.Uninstall();
            TraceLog.Uninstall();
            EventTrace.Disable();
            _ = Inspection.Emulation.ReleaseAsync();
            Inspection.ForcedStates.ReleaseAll();
            PropertyWatches.Stop(null, null);
        }
    }

    private static int CurrentProcessId()
    {
#if NET
        return Environment.ProcessId;
#else
        using var process = System.Diagnostics.Process.GetCurrentProcess();

        return process.Id;
#endif
    }
}
