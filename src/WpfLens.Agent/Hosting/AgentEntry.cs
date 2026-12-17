#if NET
using System.Runtime.InteropServices;
#endif

namespace WpfLens.Agent.Hosting;

public static class AgentEntry
{
    public static int Start(string argument) => AgentRuntime.Start(argument);

#if NET
    [UnmanagedCallersOnly]
    public static int StartNative(nint argument, int size) =>
        AgentRuntime.Start(argument == 0 ? string.Empty : Marshal.PtrToStringUni(argument, size / sizeof(char)));
#endif
}
