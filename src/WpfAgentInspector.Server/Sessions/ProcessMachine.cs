using Microsoft.Win32.SafeHandles;
using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.Server.Sessions;

internal static class ProcessMachine
{
    public static TargetArchitecture Of(SafeProcessHandle process) =>
        Win32.IsWow64Process2(process, out var processMachine, out var nativeMachine)
            ? Map(processMachine, nativeMachine, Emulated(process, processMachine, nativeMachine))
            : TargetArchitecture.Unknown;

    public static TargetArchitecture Map(ushort processMachine, ushort nativeMachine, ushort reportedMachine) =>
        Effective(processMachine, nativeMachine, reportedMachine) switch
        {
            Win32.MachineX64 => TargetArchitecture.X64,
            Win32.MachineX86 => TargetArchitecture.X86,
            Win32.MachineArm64 => TargetArchitecture.Arm64,
            _ => TargetArchitecture.Unknown,
        };

    private static ushort Effective(ushort processMachine, ushort nativeMachine, ushort reportedMachine) =>
        reportedMachine is not 0 ? reportedMachine : processMachine is Win32.MachineUnknown ? nativeMachine : processMachine;

    private static ushort Emulated(SafeProcessHandle process, ushort processMachine, ushort nativeMachine)
    {
        var nativeArm64 = processMachine is Win32.MachineUnknown && nativeMachine is Win32.MachineArm64;
        var size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Win32.ProcessMachineInformation>();

        return nativeArm64 && Win32.GetProcessInformation(process, Win32.ProcessMachineTypeInfo, out var information, size) ? information.ProcessMachine : (ushort)0;
    }
}
