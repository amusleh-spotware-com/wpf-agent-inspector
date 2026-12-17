using System.Runtime.InteropServices;

namespace WpfAgentInspector.Server.Native;

internal static partial class StdHandles
{
    private const int StandardInput = -10;
    private const int StandardOutput = -11;
    private const int StandardError = -12;
    private const uint InheritFlag = 0x1;

    public static void StopInheritance()
    {
        foreach (var handle in (int[])[StandardInput, StandardOutput, StandardError])
            SetHandleInformation(GetStdHandle(handle), InheritFlag, 0);
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint GetStdHandle(int handle);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetHandleInformation(nint handle, uint mask, uint flags);
}
