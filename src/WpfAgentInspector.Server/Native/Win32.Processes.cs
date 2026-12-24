using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace WpfAgentInspector.Server.Native;

internal static unsafe partial class Win32
{
    public const uint LimitedQueryAccess = 0x1000;

    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, char* name, ref uint size);

    [LibraryImport("ntdll.dll")]
    public static partial int NtQueryInformationProcess(SafeProcessHandle process, int informationClass, out ProcessBasicInformation information, uint size, out uint written);

    [StructLayout(LayoutKind.Sequential)]
    public struct ProcessBasicInformation
    {
        public nint ExitStatus;
        public nint EnvironmentBlock;
        public nint AffinityMask;
        public nint BasePriority;
        public nint ProcessId;
        public nint ParentProcessId;
    }
}
