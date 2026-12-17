#if NET
using System.Runtime.InteropServices;
#endif

namespace WpfAgentInspector.Agent.Hosting;

public static class AgentEntry
{
    public static int Start(string argument) => AgentRuntime.Start(argument);

#if NET
    [UnmanagedCallersOnly]
    public static int StartNative(nint argument, int size)
    {
        try
        {
            return AgentRuntime.Start(argument == 0 ? string.Empty : Marshal.PtrToStringUni(argument, size / sizeof(char)));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return Protocol.ProtocolInfo.StartFailed;
        }
    }
#endif
}
